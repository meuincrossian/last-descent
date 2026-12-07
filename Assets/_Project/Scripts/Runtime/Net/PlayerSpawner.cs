using System;
using System.Collections;
using System.Collections.Generic;
using LastDescent.Bot;
using LastDescent.Core;
using LastDescent.Player;
using LastDescent.Traps;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Net
{
    /// <summary>
    /// Server: spawns one player object per connected client at the lobby start point, plus a server-owned
    /// bot teammate in solo mode. If the online partner disconnects mid-run, the run pauses for everyone
    /// (<see cref="GameTime.SetPaused"/>, synced by a NetworkVariable) and waits (Reconnect Seconds, default 60):
    /// the next client to join takes the partner's slot and gets their position, role, HP, gold, scrap, weapons,
    /// grenades and trap slots back, then play resumes. If nobody joins in time the run ends in defeat.
    /// Players are recognised by their Unity Authentication PlayerId (<see cref="NetworkBootstrap.PlayerIdOf"/>):
    /// if a player reconnects before the server noticed their old connection drop, the old connection is dropped and
    /// the new one gets that player's avatar state back at once (lobby or run), with no pause.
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
        [Tooltip("Seconds the paused run waits for a teammate who dropped mid-run to rejoin before it ends in defeat.")]
        [SerializeField, Min(1f)] private float _reconnectSeconds = 60f;

        private readonly NetworkVariable<bool> _paused = new();
        private readonly List<NetworkObject> _spawned = new();
        private readonly Dictionary<ulong, NetworkObject> _byClient = new();
        private readonly Dictionary<PlayerAvatar, bool> _controlBeforePause = new();
        private PartnerState _lostPartner;
        private string _lostPartnerId;
        private float _reconnectDeadline;
        private NetworkObject _bot;
        private bool _runEnded;
        private RoundPhase _phase = RoundPhase.Lobby;

        /// <summary>Server: raised when the online partner left mid-run and did not rejoin in time (the run is over).</summary>
        public static event Action PartnerLost;

        /// <summary>Server: true while the run is paused, waiting for the partner who dropped mid-run.</summary>
        public static bool WaitingForPartner { get; private set; }
        /// <summary>Server: whole seconds left for the partner to rejoin while <see cref="WaitingForPartner"/>.</summary>
        public static int ReconnectSecondsLeft { get; private set; }

        /// <summary>The bot's object while one exists (server).</summary>
        public NetworkObject Bot => _bot;

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            _paused.OnValueChanged += OnPausedChanged;
            if (_paused.Value) GameTime.SetPaused(true); // joined while paused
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
            _paused.OnValueChanged -= OnPausedChanged;
            if (GameTime.IsPaused) GameTime.SetPaused(false);
            WaitingForPartner = false;
            ReconnectSecondsLeft = 0;
            GameEvents.RunEnded -= OnRunEnded;
            GameEvents.PhaseChanged -= OnPhaseChanged;
            if (!NetworkManager) return;
            NetworkManager.OnClientConnectedCallback -= OnClientConnected;
            NetworkManager.OnClientDisconnectCallback -= OnClientDisconnected;
        }

        private void OnClientConnected(ulong clientId)
        {
            if (TakeOverOlderConnection(clientId)) return;
            if (WaitingForPartner) Rejoin(clientId);
            else SpawnPlayerFor(clientId);
        }

        // The same player connected again while their old connection still counts (common on WebSocket relay): drop the
        // old connection and move their avatar state onto the new one. The old avatar leaves _byClient first, so the old
        // connection's disconnect finds no avatar and neither pauses, counts down nor despawns anything.
        private bool TakeOverOlderConnection(ulong clientId)
        {
            var boot = NetworkManager.GetComponent<NetworkBootstrap>();
            if (!boot || !boot.TryFindOlderConnection(clientId, out ulong oldClientId)) return false;

            _byClient.TryGetValue(oldClientId, out var oldObject);
            _byClient.Remove(oldClientId);
            var state = oldObject && oldObject.TryGetComponent(out PlayerAvatar oldAvatar) ? PartnerState.Capture(oldAvatar) : null;
            if (oldObject && oldObject.IsSpawned) oldObject.Despawn(true);
            Debug.Log($"[LD] Player {boot.PlayerIdOf(clientId)} reconnected as client {clientId}; dropping old client {oldClientId} (had avatar: {state != null}).", this);
            NetworkManager.DisconnectClient(oldClientId);
            if (state == null) return false; // nothing to hand over: continue as a normal join

            var no = SpawnPlayerFor(clientId, state.Position);
            if (no && no.TryGetComponent(out PlayerAvatar avatar)) state.ApplyTo(avatar);
            return true;
        }

        private NetworkObject SpawnPlayerFor(ulong clientId) => SpawnPlayerFor(clientId, NextSpawnPosition());

        private NetworkObject SpawnPlayerFor(ulong clientId, Vector3 position)
        {
            if (!_playerPrefab) { Debug.LogError("[LD] PlayerSpawner has no player prefab.", this); return null; }
            var client = NetworkManager.ConnectedClients.TryGetValue(clientId, out var c) ? c : null;
            if (client == null || client.PlayerObject) return null;

            var no = Instantiate(_playerPrefab, position, Quaternion.identity).GetComponent<NetworkObject>();
            if (!no) { Debug.LogError("[LD] Player prefab has no NetworkObject.", _playerPrefab); return null; }
            // Keep the avatar when its owner drops, so its state can still be read; OnClientDisconnected despawns it.
            no.DontDestroyWithOwner = true;
            no.SpawnAsPlayerObject(clientId, destroyWithScene: true);
            _spawned.Add(no);
            _byClient[clientId] = no;
            return no;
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
            if (clientId == NetworkManager.ServerClientId || NetworkManager.ShutdownInProgress) return;
            bool hadAvatar = _byClient.TryGetValue(clientId, out var avatarObject);
            _byClient.Remove(clientId);
            var avatar = avatarObject ? avatarObject.GetComponent<PlayerAvatar>() : null;
            if (avatarObject) StartCoroutine(DespawnNextFrame(avatarObject));

            if (_runEnded || WaitingForPartner || SessionService.CurrentMode == NetMode.Solo) return;
            // Only the loss of the last remote player pauses the run. A connection that never got an avatar (failed or
            // extra join) or a stale duplicate (the partner already reconnected on a new connection before the old one
            // timed out) used to start the countdown with the partner still in the game, ending in a false defeat.
            if (!hadAvatar || HasRemotePlayer())
            {
                Debug.Log($"[LD] Client {clientId} left (had avatar: {hadAvatar}, another remote player still in: {HasRemotePlayer()}); not the partner's last connection, no reconnect wait.", this);
                return;
            }
            if (_phase == RoundPhase.Lobby)
            {
                // Still in the lobby: just free the slot so someone can join again.
                GameEvents.RaiseNotify("Your partner left the lobby.", 3f);
                return;
            }
            // Mid-run: freeze the run and keep the partner's slot open for a while.
            _lostPartner = avatar ? PartnerState.Capture(avatar) : null;
            var boot = NetworkManager.GetComponent<NetworkBootstrap>();
            _lostPartnerId = boot ? boot.PlayerIdOf(clientId) : null;
            _reconnectDeadline = Time.unscaledTime + _reconnectSeconds;
            ReconnectSecondsLeft = Mathf.CeilToInt(_reconnectSeconds);
            WaitingForPartner = true;
            SetPaused(true, avatar);
            GameEvents.RaiseNotify("Your teammate disconnected. Waiting for them to reconnect...", 4f);
        }

        private bool HasRemotePlayer()
        {
            foreach (var kv in _byClient)
                if (kv.Key != NetworkManager.ServerClientId && kv.Value && kv.Value.IsSpawned) return true;
            return false;
        }

        // NGO may still touch the dropped player object during this frame's disconnect handling.
        private static IEnumerator DespawnNextFrame(NetworkObject no)
        {
            yield return null; // frames still run while paused (time scale 0)
            if (no && no.IsSpawned) no.Despawn(true);
        }

        private void Update()
        {
            if (!IsServer || !WaitingForPartner) return;
            float left = _reconnectDeadline - Time.unscaledTime;
            ReconnectSecondsLeft = Mathf.Max(0, Mathf.CeilToInt(left));
            if (left <= 0f) GiveUpOnPartner();
        }

        private void Rejoin(ulong clientId)
        {
            var no = SpawnPlayerFor(clientId, _lostPartner != null ? _lostPartner.Position : NextSpawnPosition());
            if (!no) return; // not a real client yet: keep waiting
            // Two-player runs have one free slot, so whoever joins takes it; the PlayerId only tells us if it is the same
            // sign-in (a relaunched build or reloaded web page signs in as a new player and still gets the slot).
            var boot = NetworkManager.GetComponent<NetworkBootstrap>();
            string joinedId = boot ? boot.PlayerIdOf(clientId) : null;
            Debug.Log($"[LD] Client {clientId} takes the dropped partner's slot (same player: {(_lostPartnerId == null || joinedId == null ? "unknown" : (joinedId == _lostPartnerId).ToString())}).", this);
            if (_lostPartner != null && no.TryGetComponent(out PlayerAvatar avatar)) _lostPartner.ApplyTo(avatar);
            _lostPartner = null;
            _lostPartnerId = null;
            WaitingForPartner = false;
            ReconnectSecondsLeft = 0;
            SetPaused(false, null);
            GameEvents.RaiseNotify("Your teammate is back!", 3f);
        }

        private void GiveUpOnPartner()
        {
            // Rule: the run needs both players. The world stays frozen under the defeat screen.
            _lostPartner = null;
            _lostPartnerId = null;
            WaitingForPartner = false;
            ReconnectSecondsLeft = 0;
            _runEnded = true;
            Debug.Log($"[LD] Defeat trigger: partner did not reconnect within {_reconnectSeconds}s (phase {_phase}).", this);
            GameEvents.RaiseNotify("Your teammate did not reconnect. The run is over.", 5f);
            PartnerLost?.Invoke();
            GameEvents.RaiseRunEnded(false);
        }

        // Server: pause/resume for everyone and stop the remaining players from acting while paused.
        private void SetPaused(bool paused, PlayerAvatar leaving)
        {
            if (paused)
            {
                _controlBeforePause.Clear();
                foreach (var p in PlayerRegistry.All)
                {
                    if (p is not PlayerAvatar a || !a || a == leaving) continue;
                    _controlBeforePause[a] = a.ControlEnabled;
                    a.ServerSetControlEnabled(false);
                }
            }
            else
            {
                foreach (var kv in _controlBeforePause) if (kv.Key) kv.Key.ServerSetControlEnabled(kv.Value);
                _controlBeforePause.Clear();
            }
            _paused.Value = paused;
        }

        private void OnPausedChanged(bool previous, bool paused) => GameTime.SetPaused(paused);

        private void OnRunEnded(bool victory) => _runEnded = true;

        private void OnPhaseChanged(RoundPhase previous, RoundPhase current) => _phase = current;

        /// <summary>What a dropped teammate gets back when they rejoin: place, role, HP, money and gear.</summary>
        private sealed class PartnerState
        {
            public Vector3 Position;
            private PlayerRole _role;
            private float _health, _maxHealth;
            private int _gold, _scrap, _energy, _activeSlot, _grenades;
            private readonly WeaponDefinition[] _weapons = new WeaponDefinition[WeaponHolder.SlotCount];
            private readonly int[] _weaponLevels = new int[WeaponHolder.SlotCount];
            private readonly TrapDefinition[] _traps = new TrapDefinition[TrapPlacer.TrapSlotCount];
            private bool _hasWeapons, _hasTraps, _hasGrenades;

            public static PartnerState Capture(PlayerAvatar a)
            {
                var s = new PartnerState { Position = a.transform.position, _role = a.Role };
                if (a.Health) { s._health = a.Health.Current; s._maxHealth = a.Health.Max; }
                if (a.Wallet) { s._gold = a.Wallet.Gold; s._scrap = a.Wallet.Scrap; }
                if (a.TryGetComponent(out WeaponHolder w))
                {
                    s._hasWeapons = true;
                    s._energy = w.Energy;
                    s._activeSlot = w.ActiveSlot;
                    for (int i = 0; i < WeaponHolder.SlotCount; i++)
                    {
                        s._weapons[i] = w.GetWeapon(i)?.Definition;
                        s._weaponLevels[i] = w.UpgradeLevel(i);
                    }
                }
                if (a.TryGetComponent(out TrapPlacer t))
                {
                    s._hasTraps = true;
                    for (int i = 0; i < TrapPlacer.TrapSlotCount; i++) s._traps[i] = t.GetTrap(i);
                }
                if (a.TryGetComponent(out GrenadeThrower g)) { s._hasGrenades = true; s._grenades = g.Count; }
                return s;
            }

            /// <summary>Server, on the freshly spawned avatar. The role goes first: it grants role loadouts that the
            /// saved values then overwrite.</summary>
            public void ApplyTo(PlayerAvatar a)
            {
                if (_role != PlayerRole.None) a.ServerAssignRole(_role);
                if (a.Health && _maxHealth > 0f) a.Health.ServerRestore(_health, _maxHealth);
                if (a.Wallet)
                {
                    a.Wallet.Add(Currency.Gold, _gold - a.Wallet.Gold);
                    a.Wallet.Add(Currency.Scrap, _scrap - a.Wallet.Scrap);
                }
                if (_hasWeapons && a.TryGetComponent(out WeaponHolder w))
                {
                    w.ServerSetLoadout(_weapons);
                    for (int i = 0; i < WeaponHolder.SlotCount; i++)
                    {
                        if (_weaponLevels[i] <= 0 || _weapons[i] == null) continue;
                        w.ServerSelect(i);
                        for (int l = 0; l < _weaponLevels[i]; l++) w.ServerUpgradeActive();
                    }
                    w.ServerSelect(_activeSlot);
                    w.ServerAddEnergy(_energy - w.Energy);
                }
                if (_hasTraps && a.TryGetComponent(out TrapPlacer t))
                    for (int i = 0; i < TrapPlacer.TrapSlotCount; i++) t.ServerSetTrap(i, _traps[i]);
                if (_hasGrenades && a.TryGetComponent(out GrenadeThrower g) && _grenades != g.Count)
                    g.ServerAdd(_grenades - g.Count); // cannot lower a full stack (no API); extra grenades are harmless
            }
        }
    }
}
