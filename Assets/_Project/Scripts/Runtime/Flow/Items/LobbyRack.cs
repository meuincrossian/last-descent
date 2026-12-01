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
            GiveFrom(_weapons, slot, interactor);
            GiveFrom(_armors, slot, interactor);
            if (_body) PunchRpc();
        }

        private static void GiveFrom(ItemPool pool, int slot, GameObject interactor)
        {
            if (!pool || pool.Items.Count == 0) return;
            var item = pool.Items[slot % pool.Items.Count];
            if (!Interactors.Give(interactor, item))
                Debug.LogWarning($"[Flow] Lobby rack: receiver refused {(item ? item.name : "null")}.");
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void PunchRpc() { if (_body) Tween.PunchScale(_body.transform, Vector3.one * 0.15f, 0.25f); }
    }
}
