using System.Collections.Generic;
using System.Text;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Net
{
    /// <summary>
    /// Root of the NetworkBootstrap prefab (NetworkManager + UnityTransport + services).
    /// Keeps exactly one bootstrap alive across scene reloads and approves connections:
    /// at most <see cref="MaxPlayers"/> clients, no automatic player object (PlayerSpawner spawns players),
    /// and no remote clients while playing solo. Clients send their Unity Authentication PlayerId as connection data
    /// (<see cref="SessionService"/>); the server keeps it per client so a player who reconnects on a new connection
    /// before the old one timed out is let in and recognised (<see cref="PlayerSpawner"/> hands them their avatar).
    /// </summary>
    [DefaultExecutionOrder(-10000)]
    [RequireComponent(typeof(NetworkManager))]
    public class NetworkBootstrap : MonoBehaviour
    {
        /// <summary>Two humans per run (the bot does not use a connection).</summary>
        public const int MaxPlayers = 2;

        private NetworkManager _manager;
        // Server: clientId -> PlayerId sent in the connection data. Cleared when a new host starts (new session).
        private readonly Dictionary<ulong, string> _playerIds = new();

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

            if (isHostSelf) { _playerIds.Clear(); response.Approved = true; return; } // new host = new session
            if (solo) { Reject(response, "The host is playing solo."); return; }
            string playerId = request.Payload is { Length: > 0 } ? Encoding.UTF8.GetString(request.Payload) : null;
            // The same player coming back while their old connection still counts is let in; PlayerSpawner drops the old one.
            bool replacesOwnConnection = TryFindConnection(playerId, request.ClientNetworkId, out _);
            if (connected >= MaxPlayers && !replacesOwnConnection) { Reject(response, "Session is full."); return; }
            if (!string.IsNullOrEmpty(playerId)) _playerIds[request.ClientNetworkId] = playerId;
            response.Approved = true;
        }

        /// <summary>Server: the Unity Authentication PlayerId the client sent when it connected, or null if unknown.</summary>
        public string PlayerIdOf(ulong clientId) => _playerIds.TryGetValue(clientId, out var id) ? id : null;

        /// <summary>
        /// Server: finds another still-connected remote client that signed in as the same player as
        /// <paramref name="clientId"/> (their old connection, not yet timed out). False if the PlayerId is unknown.
        /// </summary>
        public bool TryFindOlderConnection(ulong clientId, out ulong olderClientId) =>
            TryFindConnection(PlayerIdOf(clientId), clientId, out olderClientId);

        private bool TryFindConnection(string playerId, ulong except, out ulong clientId)
        {
            clientId = 0;
            if (string.IsNullOrEmpty(playerId)) return false;
            foreach (ulong id in _manager.ConnectedClientsIds)
            {
                if (id == except || id == NetworkManager.ServerClientId) continue;
                if (_playerIds.TryGetValue(id, out var other) && other == playerId) { clientId = id; return true; }
            }
            return false;
        }

        private static void Reject(NetworkManager.ConnectionApprovalResponse response, string reason)
        {
            response.Approved = false;
            response.Reason = reason;
        }
    }
}
