using LastDescent.Core;
using PrimeTween;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Flow
{
    /// <summary>
    /// One item for sale in the trader room. Stock is set by <see cref="Trader"/> on the server and synced by id.
    /// Buying spends the buyer's Gold only if <see cref="IItemReceiver.TryReceive"/> accepts the item, so the
    /// "carry only one potion" rule (enforced by the player) also blocks a potion purchase without charging.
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

        /// <inheritdoc/>
        public string Prompt
        {
            get
            {
                var e = Entry;
                return e == null || IsSoldOut ? "Sold out" : $"Buy {e.Item.DisplayName} ({e.Price} gold)";
            }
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
        public bool CanInteract(GameObject interactor)
        {
            var e = Entry;
            var avatar = Interactors.Avatar(interactor);
            return e != null && !IsSoldOut && avatar?.Wallet && avatar.Wallet.CanAfford(Currency.Gold, e.Price);
        }

        /// <inheritdoc/>
        public void Interact(GameObject interactor)
        {
            if (!IsServer || !CanInteract(interactor)) return;
            var e = Entry;
            var avatar = Interactors.Avatar(interactor);
            if (!Interactors.Give(interactor, e.Item))
            {
                TellRpc($"You can't carry another {e.Item.DisplayName}.", RpcTarget.Single(avatar.OwnerClientId, RpcTargetUse.Temp));
                return;
            }
            avatar.Wallet.TrySpend(Currency.Gold, e.Price);
            if (!e.Restocks) _soldOut.Value = true;
            TellRpc($"Bought {e.Item.DisplayName}.", RpcTarget.Single(avatar.OwnerClientId, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void TellRpc(string text, RpcParams rpcParams = default) => GameEvents.RaiseNotify(text, 2f);

        private void OnStockChanged(FixedString64Bytes previous, FixedString64Bytes value) => Refresh();

        private void OnSoldChanged(bool previous, bool value)
        {
            Refresh();
            if (value && _icon) Tween.Scale(_icon.transform, 0f, 0.25f, Ease.InBack);
        }

        private void Refresh()
        {
            if (!_icon) return;
            var e = Entry;
            bool show = e != null && !IsSoldOut;
            _icon.enabled = show;
            if (!show) return;
            _icon.sprite = e.Item.Icon;
            _icon.transform.localScale = Vector3.one;
        }
    }
}
