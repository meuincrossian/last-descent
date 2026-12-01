using System;
using System.Collections.Generic;
using LastDescent.Bot;
using LastDescent.Core;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Net
{
    /// <summary>
    /// Server: spawns one player object per connected client at the lobby start point, plus a server-owned
    /// bot teammate in solo mode. Ends the run with a message if the online partner disconnects mid-run.
    /// Place one in the game scene (it is an in-scene NetworkObject).
    /// </summary>
    public class PlayerSpawner : NetworkBehaviour
    {
        [Tooltip("Networked player prefab (Assets/_Project/Prefabs/Player/Player.prefab).")]
        [SerializeField] private GameObject _playerPrefab;
        [Tooltip("Prefab for the bot teammate (PlayerBot variant). Empty = use the player prefab; it must carry BotMarker + BotIntent + BotBrain.")]
        [SerializeField] private GameObject _botPrefab;
        [Tooltip("Where players appear (PlayerStart_r1_0).")]
        [SerializeField] private Transform _spawnPoint;
        [Tooltip("Offset of the second player from the spawn point.")]
        [SerializeField] private Vector2 _secondPlayerOffset = new(1.5f, 0f);

        private readonly List<NetworkObject> _spawned = new();
        private NetworkObject _bot;
        private bool _runEnded;
        private RoundPhase _phase = RoundPhase.Lobby;

        /// <summary>Server: raised when the online partner leaves mid-run (the run is over).</summary>
        public static event Action PartnerLost;

        /// <summary>The bot's object while one exists (server).</summary>
        public NetworkObject Bot => _bot;

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            if (!IsServer) return;
            NetworkManager.OnClientConnectedCallback += OnClientConnected;
            NetworkManager.OnClientDisconnectCallback += OnClientDisconnected;
            GameEvents.RunEnded += OnRunEnded;
            GameEvents.PhaseChanged += OnPhaseChanged;
            foreach (ulong id in NetworkManager.ConnectedClientsIds) SpawnPlayerFor(id);
            if (SessionService.CurrentMode == NetMode.Solo) SpawnBot();
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            GameEvents.RunEnded -= OnRunEnded;
            GameEvents.PhaseChanged -= OnPhaseChanged;
            if (!NetworkManager) return;
            NetworkManager.OnClientConnectedCallback -= OnClientConnected;
            NetworkManager.OnClientDisconnectCallback -= OnClientDisconnected;
        }

        private void OnClientConnected(ulong clientId) => SpawnPlayerFor(clientId);

        private void SpawnPlayerFor(ulong clientId)
        {
            if (!_playerPrefab) { Debug.LogError("[LD] PlayerSpawner has no player prefab.", this); return; }
            var client = NetworkManager.ConnectedClients.TryGetValue(clientId, out var c) ? c : null;
            if (client == null || client.PlayerObject) return;

            var no = Instantiate(_playerPrefab, NextSpawnPosition(), Quaternion.identity).GetComponent<NetworkObject>();
            if (!no) { Debug.LogError("[LD] Player prefab has no NetworkObject.", _playerPrefab); return; }
            no.SpawnAsPlayerObject(clientId, destroyWithScene: true);
            _spawned.Add(no);
        }

        private void SpawnBot()
        {
            if (_bot) return;
            var prefab = _botPrefab ? _botPrefab : _playerPrefab;
            if (!prefab) return;

            var go = Instantiate(prefab, NextSpawnPosition(), Quaternion.identity);
            var marker = go.GetComponent<BotMarker>();
            var no = go.GetComponent<NetworkObject>();
            if (!marker || !no)
            {
                Debug.LogError("[LD] Bot prefab needs NetworkObject + BotMarker (+ BotIntent, BotBrain). Solo runs without a bot.", prefab);
                Destroy(go);
                return;
            }
            marker.ServerSetBot(true);
            // The Player feature keeps its own bot flag (IPlayerAvatar.IsBot); it must be set before Spawn.
            if (go.TryGetComponent<LastDescent.Player.PlayerAvatar>(out var avatar)) avatar.MarkAsBot();
            no.SpawnWithOwnership(NetworkManager.ServerClientId, destroyWithScene: true);
            marker.ServerSetBot(true);
            _bot = no;
            _spawned.Add(no);
        }

        private Vector3 NextSpawnPosition()
        {
            _spawned.RemoveAll(n => !n || !n.IsSpawned);
            Vector3 origin = _spawnPoint ? _spawnPoint.position : transform.position;
            return origin + (Vector3)(_secondPlayerOffset * _spawned.Count);
        }

        private void OnClientDisconnected(ulong clientId)
        {
            if (clientId == NetworkManager.ServerClientId || _runEnded) return;
            if (SessionService.CurrentMode == NetMode.Solo) return;
            if (_phase == RoundPhase.Lobby)
            {
                // Still in the lobby: just free the slot so someone can join again.
                GameEvents.RaiseNotify("Your partner left the lobby.", 3f);
                return;
            }
            // Rule: the run needs both players. If the partner leaves mid-run, end it.
            _runEnded = true;
            GameEvents.RaiseNotify("Your partner disconnected. The run is over.", 5f);
            PartnerLost?.Invoke();
            GameEvents.RaiseRunEnded(false);
        }

        private void OnRunEnded(bool victory) => _runEnded = true;

        private void OnPhaseChanged(RoundPhase previous, RoundPhase current) => _phase = current;
    }
}
