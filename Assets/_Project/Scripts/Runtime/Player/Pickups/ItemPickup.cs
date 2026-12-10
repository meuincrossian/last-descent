using LastDescent.Core;
using LastDescent.FX;
using PrimeTween;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>
    /// Any <see cref="ItemDefinition"/> lying on the floor (what chests and racks pop out, Soul Knight style).
    /// Shows the item icon and floats "+Name" when it appears. Walking over it takes it, except a weapon
    /// when both weapon slots are full: then press E to swap. Handed over through the player's <see cref="IItemReceiver"/>.
    /// </summary>
    public class ItemPickup : Pickup, IInteractable
    {
        [Tooltip("Resolves the synced item id on clients.")]
        [SerializeField] private ItemDatabase _itemDatabase;
        [SerializeField] private SpriteRenderer _icon;
        [SerializeField] private Color _nameColor = new(1f, 0.9f, 0.45f);

        private readonly NetworkVariable<FixedString64Bytes> _itemId = new();
        private ItemDefinition _item;
        private Tween _bob;

        /// <summary>The item lying here.</summary>
        public ItemDefinition Item => _item;
        /// <inheritdoc/>
        protected override bool UsesMagnet => false;
        /// <inheritdoc/>
        public string Prompt => _item ? $"Take {_item.DisplayName}" : "Take item";

        /// <summary>
        /// Server: spawn a pickup for <paramref name="item"/> at <paramref name="at"/>, tossed in <paramref name="toss"/>.
        /// Only <paramref name="recipient"/> may take it (null = anyone).
        /// </summary>
        public static ItemPickup ServerDrop(ItemPickup prefab, ItemDefinition item, Vector2 at, Vector2 toss, IPlayerAvatar recipient)
        {
            if (!prefab || !item) return null;
            var pickup = Instantiate(prefab, at, Quaternion.identity);
            pickup._item = item;
            pickup.NetworkObject.Spawn(true);
            pickup.ServerSetRecipient(recipient);
            pickup.ServerToss(toss);
            return pickup;
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            _itemId.OnValueChanged += OnIdChanged;
            if (IsServer) _itemId.Value = _item ? new FixedString64Bytes(_item.Id) : default;
            else OnIdChanged(default, _itemId.Value);
            Show();
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            _itemId.OnValueChanged -= OnIdChanged;
            _bob.Stop();
        }

        /// <inheritdoc/>
        public bool CanInteract(GameObject interactor)
        {
            var player = interactor ? interactor.GetComponent<IPlayerAvatar>() : null;
            return _item && player != null && (Recipient == null || ReferenceEquals(Recipient, player));
        }

        /// <inheritdoc/>
        public void Interact(GameObject interactor)
        {
            if (!IsServer) return;
            var player = interactor.GetComponent<IPlayerAvatar>();
            if (player != null && CanBeCollectedBy(player)) ServerCollect(player);
        }

        /// <inheritdoc/>
        protected override bool CollectOnTouch(IPlayerAvatar player)
        {
            if (_item is not WeaponDefinition) return true;
            var holder = player.gameObject.GetComponent<WeaponHolder>();
            return holder && holder.HasEmptySlot;
        }

        /// <inheritdoc/>
        protected override bool TryApply(IPlayerAvatar player)
        {
            var receiver = player.gameObject.GetComponent<IItemReceiver>();
            return _item && receiver != null && receiver.TryReceive(_item);
        }

        /// <inheritdoc/>
        protected override void OnCollectedFeedback()
        {
            FXEvents.FloatText((Vector2)transform.position + Vector2.up * 0.6f, _item ? $"Got {_item.DisplayName}" : "Got it", Color.white);
        }

        private void OnIdChanged(FixedString64Bytes previous, FixedString64Bytes value)
        {
            if (!value.IsEmpty && _itemDatabase) _item = _itemDatabase.Get(value.ToString());
            Show();
        }

        private bool _announced;

        // Icon + a one-time "+Name" popup on every machine, then a gentle bob so it reads as "take me".
        private void Show()
        {
            if (_icon) _icon.sprite = _item ? _item.Icon : _icon.sprite;
            if (!_item || _announced) return;
            _announced = true;
            FXEvents.FloatText((Vector2)transform.position + Vector2.up * 0.8f, $"+{_item.DisplayName}", _nameColor);
            if (_icon && !_bob.isAlive)
                _bob = Tween.LocalPositionY(_icon.transform, 0.15f, 0.6f, Ease.InOutSine, -1, CycleMode.Yoyo);
        }
    }
}
