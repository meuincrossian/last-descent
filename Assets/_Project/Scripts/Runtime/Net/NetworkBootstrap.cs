using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Net
{
    /// <summary>
    /// Root of the NetworkBootstrap prefab (NetworkManager + UnityTransport + services).
    /// Keeps exactly one bootstrap alive across scene reloads and approves connections:
    /// at most <see cref="MaxPlayers"/> clients, no automatic player object (PlayerSpawner spawns players),
    /// and no remote clients while playing solo.
    /// </summary>
    [DefaultExecutionOrder(-10000)]
    [RequireComponent(typeof(NetworkManager))]
    public class NetworkBootstrap : MonoBehaviour
    {
        /// <summary>Two humans per run (the bot does not use a connection).</summary>
        public const int MaxPlayers = 2;

        private NetworkManager _manager;

        private void Awake()
        {
            var existing = NetworkManager.Singleton;
            if (existing && existing.gameObject != gameObject)
            {
                // The game scene was reloaded: the persistent bootstrap already lives in DontDestroyOnLoad.
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }
            _manager = GetComponent<NetworkManager>();
            _manager.NetworkConfig.ConnectionApproval = true;
            _manager.ConnectionApprovalCallback = Approve;
        }

        private void OnDestroy()
        {
            if (_manager) _manager.ConnectionApprovalCallback = null;
        }

        private void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            bool isHostSelf = request.ClientNetworkId == NetworkManager.ServerClientId;
            int connected = _manager.ConnectedClientsIds.Count;
            bool solo = SessionService.CurrentMode == NetMode.Solo;

            response.CreatePlayerObject = false; // PlayerSpawner spawns players manually.
            response.Pending = false;

            if (isHostSelf) { response.Approved = true; return; }
            if (solo) { Reject(response, "The host is playing solo."); return; }
            if (connected >= MaxPlayers) { Reject(response, "Session is full."); return; }
            response.Approved = true;
        }

        private static void Reject(NetworkManager.ConnectionApprovalResponse response, string reason)
        {
            response.Approved = false;
            response.Reason = reason;
        }
    }
}
