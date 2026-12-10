using LastDescent.Core;
using LastDescent.Player;
using PrimeTween;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Flow
{
    /// <summary>
    /// One item for sale in the trader room. Stock is set by <see cref="Trader"/> on the server and synced by id.
    /// Rules: attack items (guns, swords, grenades) and potions can be bought by both roles; support items (traps,
    /// armor) by the Defender only (<see cref="ShopRules.CanBuy"/>). The price shown and charged is
    /// <see cref="ShopPool.PriceOf"/> (list price × the pool's multiplier). Buying spends Gold only if
    /// <see cref="IItemReceiver.TryReceive"/> accepts the item, so a full potion slot refuses the purchase ("Full")
    /// without charging.
    /// </summary>
    public class ShopPedestal : NetworkBehaviour, IInteractable
    {
        [SerializeField] private ShopPool _pool;
        [SerializeField] private SpriteRenderer _icon;

        private readonly NetworkVariable<FixedString64Bytes> _itemId = new();
        private readonly NetworkVariable<bool> _soldOut = new();
        private ShopEntry _pending;

        /// <summary>Current entry, or null.</summary>
        public ShopEntry Entry => _pool && IsSpawned ? _pool.Find(_itemId.Value.ToString()) : null;
        /// <summary>True when the item was bought and does not restock.</summary>
        public bool IsSoldOut => IsSpawned && _soldOut.Value;
        /// <summary>Gold shown and charged for the current entry (discount applied), 0 if none.</summary>
        public int Price => _pool ? _pool.PriceOf(Entry) : 0;

        /// <inheritdoc/>
        public string Prompt
        {
            get
            {
                var e = Entry;
                if (e == null || IsSoldOut) return "Sold out";
                var local = LocalAvatar();
                if (local != null && !ShopRules.CanBuy(e.Category, local.Role)) return $"{e.Item.DisplayName} (Defender only)";
                if (local != null && e.Item is PotionDefinition && PotionFull(local, out int max))
                    return $"{e.Item.DisplayName} — Full ({max}/{max})";
                return $"Buy {e.Item.DisplayName} ({Price} gold)";
            }
        }

        // The human player on this machine (for the prompt), or null.
        private static IPlayerAvatar LocalAvatar()
        {
            var nm = NetworkManager.Singleton;
            if (!nm) return null;
            foreach (var p in PlayerRegistry.All)
                if (p != null && !p.IsBot && p.OwnerClientId == nm.LocalClientId) return p;
            return null;
        }

        // True if this player's potion slot is full. max = its carry limit.
        private static bool PotionFull(IPlayerAvatar avatar, out int max)
        {
            var slot = avatar?.gameObject.GetComponent<PotionSlot>();
            max = slot ? slot.MaxCarried : PotionRules.MaxCarried;
            return slot && slot.IsFull;
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            _itemId.OnValueChanged += OnStockChanged;
            _soldOut.OnValueChanged += OnSoldChanged;
            if (IsServer && _pending != null) { ServerSetStock(_pending); _pending = null; }
            Refresh();
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            _itemId.OnValueChanged -= OnStockChanged;
            _soldOut.OnValueChanged -= OnSoldChanged;
        }

        /// <summary>Server: put <paramref name="entry"/> on this pedestal (null clears it).</summary>
        public void ServerSetStock(ShopEntry entry)
        {
            if (!IsSpawned) { _pending = entry; return; }
            if (!IsServer) return;
            _itemId.Value = entry != null && entry.Item ? new FixedString64Bytes(entry.Item.Id) : default;
            _soldOut.Value = entry == null;
        }

        /// <inheritdoc/>
        /// <remarks>
        /// True for any player while the item is in stock, so the prompt always shows and E explains a refusal
        /// (not enough gold, Defender only, potions full) instead of the pedestal silently ignoring the player.
        /// </remarks>
        public bool CanInteract(GameObject interactor)
        {
            var avatar = Interactors.Avatar(interactor);
            return Entry != null && !IsSoldOut && avatar != null && avatar.Wallet;
        }

        /// <inheritdoc/>
        public void Interact(GameObject interactor)
        {
            if (!IsServer || !CanInteract(interactor)) return;
            var e = Entry;
            var avatar = Interactors.Avatar(interactor);
            var target = RpcTarget.Single(avatar.OwnerClientId, RpcTargetUse.Temp);
            int price = Price;
            if (!ShopRules.CanBuy(e.Category, avatar.Role)) { TellRpc($"Only the Defender can use {e.Item.DisplayName}.", target); return; }
            if (e.Item is PotionDefinition && PotionFull(avatar, out int max)) { TellRpc($"Full — you already carry {max} potions.", target); return; }
            if (!avatar.Wallet.CanAfford(Currency.Gold, price)) { TellRpc($"Need {price} gold.", target); return; }
            if (!Interactors.Give(interactor, e.Item))
            {
                TellRpc(e.Item is PotionDefinition ? "Full — no room for another potion." : $"You can't carry another {e.Item.DisplayName}.", target);
                return;
            }
            avatar.Wallet.TrySpend(Currency.Gold, price);
            if (!e.Restocks) _soldOut.Value = true;
            TellRpc($"Bought {e.Item.DisplayName} for {price} gold.", target);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void TellRpc(string text, RpcParams rpcParams = default) => GameEvents.RaiseNotify(text, 2f);

        private void OnStockChanged(FixedString64Bytes previous, FixedString64Bytes value) => Refresh();

        private void OnSoldChanged(bool previous, bool value)
        {
            Refresh();
            if (value && _icon) Tween.Scale(_icon.transform, 0f, 0.25f, Ease.InBack);
        }

        // Playtest 2: icons were not visible on the pedestals. Draw them on the FX layer with an unlit material
        // (dark rooms can't hide them), at a fixed on-screen size whatever the sprite's pixels-per-unit, and bob.
        private const float IconWorldSize = 0.9f;
        private static Material s_unlit;
        private Vector3 _iconScale = Vector3.one;
        private Vector3 _iconBase;
        private bool _iconSetUp;
        private Tween _bob;

        private void SetUpIcon()
        {
            if (_iconSetUp) return;
            _iconSetUp = true;
            _iconBase = _icon.transform.localPosition;
            _icon.sortingLayerName = Layers.SortFX;
            _icon.sortingOrder = 20;
            if (!s_unlit)
            {
                var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (shader) s_unlit = new Material(shader);
            }
            if (s_unlit) _icon.sharedMaterial = s_unlit;
        }

        private void Refresh()
        {
            if (!_icon) return;
            SetUpIcon();
            var e = Entry;
            bool show = e != null && !IsSoldOut && e.Item.Icon;
            _icon.enabled = show;
            if (!show) { if (_bob.isAlive) _bob.Stop(); return; }
            _icon.sprite = e.Item.Icon;
            var size = e.Item.Icon.bounds.size;
            float largest = Mathf.Max(size.x, size.y);
            _iconScale = Vector3.one * (largest > 0f ? IconWorldSize / largest : 1f);
            _icon.transform.localScale = _iconScale;
            _icon.transform.localPosition = _iconBase;
            if (!_bob.isAlive)
                _bob = Tween.LocalPositionY(_icon.transform, _iconBase.y + 0.12f, 0.9f, Ease.InOutSine, cycles: -1, cycleMode: CycleMode.Yoyo);
        }

        /// <inheritdoc/>
        public override void OnDestroy()
        {
            if (_bob.isAlive) _bob.Stop();
            base.OnDestroy();
        }
    }
}
