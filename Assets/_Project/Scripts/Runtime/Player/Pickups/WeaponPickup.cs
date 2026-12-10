using LastDescent.Core;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>
    /// A weapon on the floor. Walking over it takes it only if the player has an empty slot;
    /// otherwise press E (it is an <see cref="IInteractable"/>) to swap it with the active weapon.
    /// </summary>
    public class WeaponPickup : Pickup, IInteractable
    {
        [Tooltip("Weapon shown when placed in a scene or prefab (server may override with ServerSetWeapon).")]
        [SerializeField] private WeaponDefinition _weapon;
        [Tooltip("Resolves the synced id on clients.")]
        [SerializeField] private ItemDatabase _itemDatabase;
        [SerializeField] private SpriteRenderer _icon;

        private readonly NetworkVariable<FixedString64Bytes> _weaponId = new();

        /// <summary>The weapon lying here.</summary>
        public WeaponDefinition Weapon => _weapon;

        /// <inheritdoc/>
        protected override bool UsesMagnet => false;

        /// <inheritdoc/>
        public string Prompt => _weapon ? $"Take {_weapon.DisplayName}" : "Take weapon";

        /// <summary>Server, before Spawn (or after): choose the weapon.</summary>
        public void ServerSetWeapon(WeaponDefinition weapon)
        {
            _weapon = weapon;
            if (IsSpawned && IsServer) _weaponId.Value = weapon ? new FixedString64Bytes(weapon.Id) : default;
            RefreshIcon();
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            _weaponId.OnValueChanged += OnIdChanged;
            if (IsServer) _weaponId.Value = _weapon ? new FixedString64Bytes(_weapon.Id) : default;
            else OnIdChanged(default, _weaponId.Value);
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn() => _weaponId.OnValueChanged -= OnIdChanged;

        /// <inheritdoc/>
        public bool CanInteract(GameObject interactor) => _weapon && interactor.GetComponent<WeaponHolder>();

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
            var holder = player.gameObject.GetComponent<WeaponHolder>();
            return holder && holder.HasEmptySlot;
        }

        /// <inheritdoc/>
        protected override bool TryApply(IPlayerAvatar player)
        {
            var holder = player.gameObject.GetComponent<WeaponHolder>();
            return _weapon && holder && holder.ServerReceive(_weapon);
        }

        private void OnIdChanged(FixedString64Bytes previous, FixedString64Bytes value)
        {
            if (!value.IsEmpty && _itemDatabase && _itemDatabase.Get(value.ToString()) is WeaponDefinition w) _weapon = w;
            RefreshIcon();
        }

        private void RefreshIcon()
        {
            if (_icon) _icon.sprite = _weapon ? _weapon.Icon : null;
        }
    }
}
