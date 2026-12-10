using LastDescent.Core;
using PrimeTween;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Flow
{
    /// <summary>
    /// Lobby shelf with the starting gear. Each player takes once: one melee weapon and one armor.
    /// Picks rotate through the lists so the two players get different items when possible.
    /// </summary>
    public class LobbyRack : NetworkBehaviour, IInteractable
    {
        [SerializeField] private ItemPool _weapons;
        [SerializeField] private ItemPool _armors;
        [SerializeField] private SpriteRenderer _body;
        [Tooltip("Gear pops out on the floor as this pickup (empty = handed straight to the player).")]
        [SerializeField] private LastDescent.Player.ItemPickup _pickupPrefab;

        private NetworkList<ulong> _claimedBy;

        /// <inheritdoc/>
        public string Prompt => "Take starting gear";

        private void Awake() => _claimedBy = new NetworkList<ulong>();

        /// <inheritdoc/>
        public bool CanInteract(GameObject interactor)
        {
            var avatar = Interactors.Avatar(interactor);
            return IsSpawned && avatar != null && !_claimedBy.Contains(avatar.OwnerClientId + (avatar.IsBot ? 1000UL : 0UL));
        }

        /// <inheritdoc/>
        public void Interact(GameObject interactor)
        {
            if (!IsServer || !CanInteract(interactor)) return;
            var avatar = Interactors.Avatar(interactor);
            int slot = _claimedBy.Count;
            _claimedBy.Add(avatar.OwnerClientId + (avatar.IsBot ? 1000UL : 0UL));
            var items = new System.Collections.Generic.List<ItemDefinition>();
            Pick(_weapons, slot, items);
            Pick(_armors, slot, items);
            ItemSpill.Spill(_pickupPrefab, items, transform.position, interactor);
            if (_body) PunchRpc();
        }

        private static void Pick(ItemPool pool, int slot, System.Collections.Generic.List<ItemDefinition> into)
        {
            if (pool && pool.Items.Count > 0) into.Add(pool.Items[slot % pool.Items.Count]);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void PunchRpc() { if (_body) Tween.PunchScale(_body.transform, Vector3.one * 0.15f, 0.25f); }
    }
}
