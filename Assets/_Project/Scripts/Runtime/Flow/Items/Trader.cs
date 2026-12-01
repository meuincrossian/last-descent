using LastDescent.Core;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Flow
{
    /// <summary>
    /// The merchant of room 5. Shows the art pack's Merchant prefab as a local visual and, on the server,
    /// rolls this run's stock from a <see cref="ShopPool"/> onto its <see cref="ShopPedestal"/>s.
    /// </summary>
    public class Trader : NetworkBehaviour, IInteractable
    {
        [SerializeField] private ShopPool _pool;
        [SerializeField] private ShopPedestal[] _pedestals = new ShopPedestal[0];
        [Tooltip("Art pack Merchant prefab (Assets/LastDescentCharacterPack/Prefabs/Merchant.prefab).")]
        [SerializeField] private GameObject _merchantVisual;
        [Tooltip("Fixed seed for testing; -1 = random each run.")]
        [SerializeField] private int _seed = -1;

        private bool _stocked;

        /// <inheritdoc/>
        public string Prompt => "Talk";

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            if (_merchantVisual && transform.childCount == 0)
                Instantiate(_merchantVisual, transform.position, Quaternion.identity, transform);
            if (IsServer) ServerRestock();
        }

        /// <summary>Server: roll stock once per run (idempotent).</summary>
        public void ServerRestock()
        {
            if (!IsServer || _stocked || !_pool) return;
            _stocked = true;
            int seed = _seed >= 0 ? _seed : Random.Range(0, int.MaxValue);
            var stock = _pool.Roll(_pedestals.Length, seed);
            for (int i = 0; i < _pedestals.Length; i++)
                if (_pedestals[i]) _pedestals[i].ServerSetStock(i < stock.Count ? stock[i] : null);
        }

        /// <inheritdoc/>
        public bool CanInteract(GameObject interactor) => Interactors.Avatar(interactor) != null;

        /// <inheritdoc/>
        public void Interact(GameObject interactor)
        {
            var avatar = Interactors.Avatar(interactor);
            if (IsServer && avatar != null)
                GreetRpc(RpcTarget.Single(avatar.OwnerClientId, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void GreetRpc(RpcParams rpcParams = default) =>
            GameEvents.RaiseNotify("\"Spend your gold wisely, raiders. The Guardian waits beyond.\"", 3f);

        /// <summary>Builder use.</summary>
        public void EditorSet(ShopPedestal[] pedestals) => _pedestals = pedestals;
    }
}
