using System;
using System.Collections;
using System.Collections.Generic;
using AncientDungeon;
using LastDescent.Core;
using LastDescent.FX;
using LastDescent.Maya;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastDescent.Flow
{
    /// <summary>
    /// Server state machine of one run (<see cref="RoundPhase"/>): rooms, gates, role split, corridor defense,
    /// shards, trader, boss gate, boss hand-off, Ancient Seal finale, victory and defeat/restart.
    /// Phase, guide step, gate states and the active build corridor are synced with NetworkVariables so every
    /// machine raises <see cref="GameEvents.PhaseChanged"/> and drives its local gates/visuals the same way.
    /// The boss fight itself belongs to the Boss feature: see <see cref="BossEncounter"/>.
    /// An online run first waits in the co-op lobby (<see cref="InCoopLobby"/>: guest READY, host map pick and START GAME).
    /// </summary>
    public class RunDirector : NetworkBehaviour
    {
        private const int EasyRoom = 2, MediumRoom = 3, HardRoom = 4, TraderRoom = 5, BossRoom = 6;
        private const string Entrance = "entrance", Exit = "exit";

        private static RunDirector s_instance;
        private static bool s_restartPending;

        [Header("Data")]
        [SerializeField] private FlowTuning _tuning;
        [Header("Scene")]
        [SerializeField] private DungeonMap _map;
        [SerializeField] private ShardSystem _shards;
        [SerializeField] private SurvivalSystem _survival;
        [SerializeField] private GuideDirector _guide;
        [SerializeField] private ResonanceFX _resonance;
        [SerializeField] private SealAssemblyFX _assembly;
        [SerializeField] private Trader _trader;
        [Header("Prefabs & rewards")]
        [SerializeField] private RoleChest _attackChestPrefab;
        [SerializeField] private RoleChest _defenseChestPrefab;
        [Tooltip("Relic given to each player by the sealed altar (optional).")]
        [SerializeField] private ItemDefinition _relic;

        private readonly NetworkVariable<RoundPhase> _phase = new(RoundPhase.Lobby);
        private readonly NetworkVariable<GuideStep> _guideStep = new(GuideStep.None);
        private readonly NetworkVariable<ushort> _doorMask = new();
        private readonly NetworkVariable<byte> _activeCorridor = new();
        private readonly NetworkVariable<byte> _roundsCleared = new();
        // Co-op lobby (before the run): the run waits in RoundPhase.Lobby until the host presses START GAME.
        private readonly NetworkVariable<bool> _lobbyOpen = new(true);
        private readonly NetworkVariable<bool> _guestReady = new();
        private readonly NetworkVariable<byte> _selectedMap = new();

        // Server-only progress
        private readonly HashSet<IEnemySpawner> _subscribed = new();
        private IPlayerAvatar _attacker, _defender;
        private bool _busy, _room3Cleared, _corridor2Defended, _corridor3Opened, _corridor3Started, _corridor3Defended, _room4Cleared;
        private bool _bossGateOpen, _resonating, _vestibuleHintShown, _bossDefeated, _openingSkipped;
        private float _corridor3OpenedAt, _bossGatherStart = -1f;

        /// <summary>The live director, or null.</summary>
        public static RunDirector Instance => s_instance;
        /// <summary>Server: raised just before the scene reloads for a new run (reset per-run state here).</summary>
        public static event Action RunRestarting;
        /// <summary>Every machine: the guide step changed.</summary>
        public event Action<GuideStep> GuideStepChanged;

        /// <summary>Current phase (every machine).</summary>
        public RoundPhase Phase => IsSpawned ? _phase.Value : RoundPhase.Lobby;
        /// <summary>Rounds won so far, 0..4 (HUD "PASS x/4"): easy room, medium room, hard room, boss.</summary>
        public int RoundsCleared => IsSpawned ? _roundsCleared.Value : 0;
        /// <summary>Every machine: <see cref="RoundsCleared"/> changed. Arg: new value.</summary>
        public event System.Action<int> RoundsClearedChanged;
        /// <summary>Current guide step (every machine).</summary>
        public GuideStep GuideStep => IsSpawned ? _guideStep.Value : GuideStep.None;
        /// <summary>Team shard inventory.</summary>
        public ShardInventory Shards => _shards ? _shards.Inventory : default;

        /// <summary>
        /// Number of chapter maps that can be played today (the first ones in the lobby's map list):
        /// THE DESCENT (this run) and MAYA TEMPLE (its own scene, <see cref="MayaTemple"/>).
        /// </summary>
        public const int PlayableMaps = 2;
        /// <summary>
        /// Every machine: true while the co-op lobby is open (online run not started yet; players are frozen).
        /// Closed by <see cref="ServerStartGame"/>, at once in solo (bot teammate) and after a restart.
        /// </summary>
        public bool InCoopLobby => IsSpawned && _lobbyOpen.Value && _phase.Value == RoundPhase.Lobby;
        /// <summary>Every machine: the guest pressed READY in the co-op lobby.</summary>
        public bool GuestReady => IsSpawned && _guestReady.Value;
        /// <summary>Every machine: index of the map the host picked in the co-op lobby.</summary>
        public int SelectedMap => IsSpawned ? _selectedMap.Value : 0;
        /// <summary>Every machine: the host may press START GAME (2 players connected and the guest is ready).</summary>
        public bool CanStartGame => InCoopLobby && _guestReady.Value && PlayerRegistry.All.Count >= 2;

        /// <summary>Boss: call on the server when the Guardian dies (same as <see cref="BossEncounter.ReportDefeated"/>).</summary>
        public static void ReportBossDefeated(Vector2 where) => BossEncounter.ReportDefeated(where);

        private float Tune(Func<FlowTuning, float> get, float fallback) => _tuning ? get(_tuning) : fallback;

        // ───────────────────────────── lifecycle

        private void Awake() => SceneSingletonHelper.Register(ref s_instance, this);

        /// <inheritdoc/>
        public override void OnDestroy()
        {
            SceneSingletonHelper.Unregister(ref s_instance, this);
            base.OnDestroy();
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            _phase.OnValueChanged += OnPhaseChanged;
            _guideStep.OnValueChanged += OnGuideStepChanged;
            _doorMask.OnValueChanged += OnDoorMaskChanged;
            _activeCorridor.OnValueChanged += OnActiveCorridorChanged;
            _roundsCleared.OnValueChanged += OnRoundsClearedChanged;

            if (IsServer)
            {
                if (_survival) { _survival.PhaseProvider = () => Phase; _survival.ServerTeamFailed += ServerDefeat; }
                SealCore.Destroyed += OnCoreDestroyed;
                BossEncounter.Defeated += OnBossDefeated;
                GameEvents.RunEnded += OnRunEndedFallback;
                GameEvents.RoleAssigned += OnRoleAssigned;
                if (_map) EnterLobby(); else Debug.LogError("[Flow] RunDirector has no DungeonMap.", this);
            }
            ApplyDoors(false);
            ApplyBuildZones(_activeCorridor.Value);
            if (_guide) _guide.SetStep(_guideStep.Value);
            GameEvents.RaisePhaseChanged(_phase.Value, _phase.Value);
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            _phase.OnValueChanged -= OnPhaseChanged;
            _guideStep.OnValueChanged -= OnGuideStepChanged;
            _doorMask.OnValueChanged -= OnDoorMaskChanged;
            _activeCorridor.OnValueChanged -= OnActiveCorridorChanged;
            _roundsCleared.OnValueChanged -= OnRoundsClearedChanged;
            if (!IsServer) return;
            if (_survival) _survival.ServerTeamFailed -= ServerDefeat;
            SealCore.Destroyed -= OnCoreDestroyed;
            BossEncounter.Defeated -= OnBossDefeated;
            GameEvents.RunEnded -= OnRunEndedFallback;
            GameEvents.RoleAssigned -= OnRoleAssigned;
            foreach (var s in _subscribed) { s.EncounterCleared -= OnEncounterCleared; s.PressureCleared -= OnPressureCleared; }
            _subscribed.Clear();
        }

        // ───────────────────────────── phase machine (server)

        private void SetPhase(RoundPhase next)
        {
            if (!IsServer) return;
            if (!PhaseTable.CanTransition(_phase.Value, next))
            {
                Debug.LogWarning($"[Flow] Illegal phase change {_phase.Value} -> {next}", this);
                return;
            }
            _phase.Value = next;
            switch (next)
            {
                case RoundPhase.Round1Easy: EnterRound1(); break;
                case RoundPhase.RoleSplit: EnterRoleSplit(); break;
                case RoundPhase.Round2Medium: EnterRound2(); break;
                case RoundPhase.Round3Hard: EnterRound3(); break;
                case RoundPhase.Reunion: EnterReunion(); break;
                case RoundPhase.Trader: _guideStep.Value = GuideStep.ToBossGate; break;
                case RoundPhase.BossVestibule: TryResonance(); break;
                case RoundPhase.Round4Boss: EnterBoss(); break;
                case RoundPhase.Victory: EnterVictory(); break;
                case RoundPhase.Defeat: EnterDefeat(); break;
            }
        }

        private void Update()
        {
            // Paused while a teammate reconnects (PlayerSpawner): no phase can advance on a missing player.
            if (!IsServer || !IsSpawned || !_map || GameTime.IsPaused) return;
            TickCorridor3Start();
            if (_busy) return;

            switch (_phase.Value)
            {
                case RoundPhase.Lobby:
                    if (_lobbyOpen.Value) { TickCoopLobby(); break; }
                    if (PlayerRegistry.All.Count < (_tuning ? _tuning.MinPlayers : 2)) break;
                    if (_tuning && _tuning.SkipOpeningRound) StartInCorridor();
                    else if (AllAliveIn(EasyRoom)) SetPhase(RoundPhase.Round1Easy);
                    break;
                case RoundPhase.RoleSplit: TickRoleSplit(); break;
                case RoundPhase.Round2Medium:
                    if (_room3Cleared && _attacker != null && InRoom(_attacker, HardRoom)) SetPhase(RoundPhase.Round3Hard);
                    break;
                case RoundPhase.Reunion:
                    if (AnyIn(p => _map.IsInRoom(TraderRoom, Pos(p)))) SetPhase(RoundPhase.Trader);
                    break;
                case RoundPhase.Trader:
                    if (AnyIn(p => _map.IsInVestibule(Pos(p)))) SetPhase(RoundPhase.BossVestibule);
                    break;
                case RoundPhase.BossVestibule: TickVestibule(); break;
            }
        }

        // Lobby ────────────────────────────────────────────────

        private void OnRoundsClearedChanged(byte previous, byte value) => RoundsClearedChanged?.Invoke(value);

        private void EnterLobby()
        {
            _roundsCleared.Value = 0;
            _openingSkipped = false;
            CloseAllDoorsExcept(_map.Door(1, Exit), _map.Door(1, Entrance));
            _guideStep.Value = GuideStep.None;
            _activeCorridor.Value = 0;
            // A restart after defeat goes straight back into the run, as before the co-op lobby existed.
            if (s_restartPending) { s_restartPending = false; _lobbyOpen.Value = false; ResetPlayersForNewRun(); }
        }

        // Server, every frame while the co-op lobby is open: keep players frozen, drop READY when the guest leaves,
        // and close the lobby at once when a bot is the teammate (solo skips the lobby).
        private void TickCoopLobby()
        {
            bool bot = false;
            foreach (var p in PlayerRegistry.All)
            {
                if (p.IsBot) bot = true;
                p.ServerSetControlEnabled(false); // no-op once false (NetworkVariable ignores equal values)
            }
            if (bot) { CloseCoopLobby(); return; }
            if (_guestReady.Value && PlayerRegistry.All.Count < 2) _guestReady.Value = false;
        }

        private void CloseCoopLobby()
        {
            _lobbyOpen.Value = false;
            _guestReady.Value = false;
            foreach (var p in PlayerRegistry.All) p.ServerSetControlEnabled(true);
        }

        /// <summary>Host: pick the chapter map (only the first <see cref="PlayableMaps"/> can be picked).</summary>
        public void ServerSelectMap(int index)
        {
            if (!IsServer || !InCoopLobby || index < 0 || index >= PlayableMaps) return;
            _selectedMap.Value = (byte)index;
        }

        /// <summary>
        /// Host: START GAME, if <see cref="CanStartGame"/>. THE DESCENT closes the co-op lobby and lets the run begin;
        /// MAYA TEMPLE loads its own scene for both machines (this scene unloads).
        /// </summary>
        public void ServerStartGame()
        {
            if (!IsServer || !CanStartGame) return;
            if (_selectedMap.Value == MayaTemple.MapIndex) { MayaTemple.ServerLoad(NetworkManager); return; }
            CloseCoopLobby();
        }

        /// <summary>Guest: press READY (true) or CANCEL (false) in the co-op lobby.</summary>
        public void RequestGuestReady(bool ready)
        {
            if (IsSpawned && !IsServer) SetGuestReadyRpc(ready);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SetGuestReadyRpc(bool ready)
        {
            if (!InCoopLobby) return;
            _guestReady.Value = ready && PlayerRegistry.All.Count >= 2;
        }

        // Round 1 ──────────────────────────────────────────────

        private void EnterRound1()
        {
            SetDoor(_map.Door(1, Entrance), true);
            NotifyRpc("Round 1 — clear the chamber together.", 2.5f);
            BeginPillar(EasyRoom, SpawnerMode.RoomEncounter, null);
        }

        private IEnumerator Round1Won()
        {
            _roundsCleared.Value = 1;
            int gold = AwardRoundClearGold();
            if (gold > 0) NotifyRpc($"Round 1 cleared! +{gold} gold each.", 2f);
            _busy = true;
            _shards.ServerReveal(ShardRules.Ember, _map.PillarPosition(EasyRoom));
            yield return new WaitForSeconds(Tune(t => t.ShardGlowSeconds, 1f) + ShardPickupVisual.FlySeconds + 0.4f);
            ShakeRpc(_map.RoomCenter(EasyRoom), Tune(t => t.TremorStrength, 0.8f));
            NotifyRpc("The ground trembles... the dungeon is changing.", 3f);
            yield return new WaitForSeconds(Tune(t => t.TremorSeconds, 1.5f));
            _busy = false;
            SetPhase(RoundPhase.RoleSplit);
        }

        // Opening skipped (prototype start) ───────────────────

        /// <summary>
        /// Both players start in corridor 2, in front of the role-split gate. The easy room counts as won:
        /// its shard (Ember) is handed over at once and its pillar later feeds the Defender's corridor.
        /// </summary>
        private void StartInCorridor()
        {
            int i = 0;
            foreach (var p in PlayerRegistry.All)
                p.ServerTeleport(_tuning.CorridorStart + new Vector2(0f, (i++ - 0.5f) * 1.2f));
            // Shard I and "stage 1 cleared" come at the gate (Split), not on spawn: playtest 1 read an instant
            // shard + PASS 1/4 at spawn as "we already passed stage 1".
            _openingSkipped = true;
            NotifyRpc("Run through the gate: the first one in becomes the Attacker!", 4f);
            SetPhase(RoundPhase.RoleSplit);
        }

        // Role split ───────────────────────────────────────────

        private void EnterRoleSplit()
        {
            SetDoor(_map.Door(2, Exit), false);
            SetDoor(_map.Door(2, Entrance), false);
            SetDoor(_map.Door(3, Exit), true);
            _guideStep.Value = GuideStep.ToSplitGate;
        }

        private void TickRoleSplit()
        {
            var gate = _map.Door(2, Entrance);
            if (!gate) return;
            float line = gate.transform.position.x + Tune(t => t.GateCrossMargin, 0.6f);
            foreach (var p in PlayerRegistry.All)
                if (IsAlive(p) && Pos(p).x > line) { Split(p, gate); return; }
        }

        private void Split(IPlayerAvatar first, DoorController gate)
        {
            _attacker = first;
            _attacker.ServerAssignRole(PlayerRole.Attacker);
            foreach (var p in PlayerRegistry.All)
            {
                if (p == first) continue;
                _defender = p;
                p.ServerAssignRole(PlayerRole.Defender);
                if (Pos(p).x > gate.transform.position.x && _map.DefenderCorridorPoint)
                    p.ServerTeleport(_map.DefenderCorridorPoint.position);
                break;
            }
            SetDoor(gate, true);
            if (_openingSkipped)
            {
                _roundsCleared.Value = 1;
                _shards.ServerReveal(ShardRules.Ember, Pos(first));
            }
            ShakeRpc(gate.transform.position, Tune(t => t.GateSlamStrength, 0.5f));
            NotifyRpc("The gate slams shut! The dungeon has split you apart.", 3f);
            SpawnChest(_attackChestPrefab, _map.AttackChestPoint);
            if (_defender != null) SpawnChest(_defenseChestPrefab, _map.DefenseChestPoint);
            SetPhase(RoundPhase.Round2Medium);
        }

        // A teammate who rejoins mid-run gets a new avatar with their old role: point the role slot at it.
        private void OnRoleAssigned(GameObject player, PlayerRole role)
        {
            var avatar = player ? player.GetComponent<IPlayerAvatar>() : null;
            if (!IsServer || avatar == null) return;
            if (role == PlayerRole.Attacker) _attacker = avatar;
            else if (role == PlayerRole.Defender) _defender = avatar;
        }

        private void SpawnChest(RoleChest prefab, Transform at)
        {
            if (!prefab || !at) return;
            var chest = Instantiate(prefab, at.position, Quaternion.identity);
            chest.NetworkObject.Spawn(true);
        }

        // Round 2 ──────────────────────────────────────────────

        private void EnterRound2()
        {
            BeginPillar(MediumRoom, SpawnerMode.RoomEncounter, null);
            if (_defender == null) { _corridor2Defended = true; _guideStep.Value = GuideStep.None; return; }
            var core = SealCore.ForCorridor(2);
            if (core) core.ServerSetActive(true);
            _activeCorridor.Value = 2;
            BeginPillar(EasyRoom, SpawnerMode.CorridorPressure, core ? core.transform : null);
            PausePillar(EasyRoom);
            _guideStep.Value = GuideStep.DefendCorridor2;
        }

        // Shard II comes as soon as the Attacker clears the first chamber (user decision after playtest 3), and the
        // Defender's corridor-2 defense stops there: its monsters are removed, so nothing keeps attacking.
        private void Room3Won()
        {
            _roundsCleared.Value = 2;
            _room3Cleared = true;
            int gold = AwardRoundClearGold();
            _shards.ServerReveal(ShardRules.Arcane, _map.PillarPosition(MediumRoom));
            StopPillar(EasyRoom, true);
            Corridor2Defended();
            SetDoor(_map.Door(3, Exit), false);
            SetDoor(_map.Door(3, Entrance), false);
            _guideStep.Value = GuideStep.AttackerToRoom4;
            NotifyRpc(gold > 0
                ? $"Chamber cleared. Shard II is yours. +{gold} gold each. The Knight presses on."
                : "Chamber cleared. Shard II is yours. The Knight presses on.", 3f);
        }

        // Round 3 ──────────────────────────────────────────────

        private void EnterRound3()
        {
            SetDoor(_map.Door(3, Entrance), true);
            BeginPillar(HardRoom, SpawnerMode.RoomEncounter, null);
            if (_defender == null) { _corridor3Defended = true; _guideStep.Value = GuideStep.None; return; }
            if (_corridor2Defended) OpenCorridor3(); // else when the corridor-2 defense ends (Corridor2Defended)
        }

        private void Corridor2Defended()
        {
            if (_corridor2Defended) return;
            _corridor2Defended = true;
            var core = SealCore.ForCorridor(2);
            if (core) core.ServerSetActive(false);
            if (_activeCorridor.Value == 2) _activeCorridor.Value = 0;
            if (_phase.Value >= RoundPhase.Round3Hard && _defender != null) OpenCorridor3();
        }

        // The Defender moves on to corridor 3 once Round 3 has begun AND their corridor-2 defense is over.
        private void OpenCorridor3()
        {
            if (_corridor3Opened) return;
            _corridor3Opened = true;
            _corridor3OpenedAt = Time.time;
            SetDoor(_map.Door(2, Entrance), false); // the Defender's way to corridor 3
            var core = SealCore.ForCorridor(3);
            if (core) core.ServerSetActive(true);
            _activeCorridor.Value = 3;
            if (_phase.Value == RoundPhase.Round3Hard) _guideStep.Value = GuideStep.DefendCorridor3;
            NotifyRpc("Engineer: move to the next corridor and guard its Seal Core.", 3f);
        }

        // Corridor-3 pressure starts when the Defender reaches its build zone (or after the relocate timeout), in any
        // phase: it no longer depends on the Attacker still being in Round 3.
        private void TickCorridor3Start()
        {
            if (!_corridor3Opened || _corridor3Started || _corridor3Defended || _defender == null) return;
            if (PhaseTable.IsTerminal(_phase.Value)) return;
            var zone = BuildZone.ForCorridor(3);
            bool arrived = zone && zone.Contains(Pos(_defender));
            if (!arrived && Time.time - _corridor3OpenedAt < Tune(t => t.DefenderRelocateTimeout, 25f)) return;
            _corridor3Started = true;
            var core = SealCore.ForCorridor(3);
            BeginPillar(MediumRoom, SpawnerMode.CorridorPressure, core ? core.transform : null);
            PausePillar(MediumRoom);
        }

        // Corridor-3 defense over (full count dead, or stopped when the Attacker clears room 4). Shard II is granted
        // in Room3Won, so this only switches the core off.
        private void Corridor3Defended()
        {
            if (_corridor3Defended) return;
            _corridor3Defended = true;
            var core = SealCore.ForCorridor(3);
            if (core) core.ServerSetActive(false);
            if (_activeCorridor.Value == 3) _activeCorridor.Value = 0;
        }

        private IEnumerator Room4Won()
        {
            _roundsCleared.Value = 3;
            _busy = true;
            _room4Cleared = true;
            int gold = AwardRoundClearGold();
            if (gold > 0) NotifyRpc($"Round 3 cleared! +{gold} gold each.", 2f);
            _shards.ServerReveal(ShardRules.Crimson, _map.PillarPosition(HardRoom));
            // Same rule as Shard II: the shard stops the Defender's corridor fight, so the reunion starts clean.
            if (_corridor3Started) StopPillar(MediumRoom, true);
            Corridor3Defended();
            yield return new WaitForSeconds(Tune(t => t.ShardGlowSeconds, 1f) + ShardPickupVisual.FlySeconds + 0.4f);
            _busy = false;
            SetPhase(RoundPhase.Reunion);
        }

        // Reunion / trader / vestibule ─────────────────────────

        private void EnterReunion()
        {
            CloseAllDoorsExcept(AllDoorsBut(_map.BossGate));
            _guideStep.Value = GuideStep.ToTrader;
            if (_trader) _trader.ServerRestock();
            NotifyRpc("The gates open. The raiders are reunited!", 3f);
        }

        private void TryResonance()
        {
            if (_bossGateOpen || _resonating) return;
            var inv = Shards;
            if (!inv.HasResonance)
            {
                if (_vestibuleHintShown) return;
                _vestibuleHintShown = true;
                NotifyRpc($"The gate does not answer... ({Mathf.Min(inv.Count, 3)}/3 shards)", 3f);
                return;
            }
            StartCoroutine(Resonate());
        }

        private IEnumerator Resonate()
        {
            _resonating = true;
            float seconds = Tune(t => t.ResonanceSeconds, 2f);
            ResonanceRpc(seconds);
            NotifyRpc("The three shards resonate with the ancient gate...", seconds + 1f);
            yield return new WaitForSeconds(seconds);
            SetDoor(_map.BossGate, false);
            ShakeRpc(_map.BossGate ? (Vector2)_map.BossGate.transform.position : Vector2.zero, 0.4f);
            _bossGateOpen = true;
            _resonating = false;
        }

        private void TickVestibule()
        {
            if (!_bossGateOpen) { TryResonance(); return; }
            if (AllAliveIn(BossRoom)) { SetPhase(RoundPhase.Round4Boss); return; }
            if (!AnyIn(p => InRoom(p, BossRoom))) { _bossGatherStart = -1f; return; }
            if (_bossGatherStart < 0f) _bossGatherStart = Time.time;
            if (Time.time - _bossGatherStart < Tune(t => t.BossGatherSeconds, 4f)) return;

            var gate = _map.BossGate;
            Vector2 inside = gate ? (Vector2)gate.transform.position + new Vector2(3f, 4.5f) : _map.RoomCenter(BossRoom);
            foreach (var p in PlayerRegistry.All) if (IsAlive(p) && !InRoom(p, BossRoom)) p.ServerTeleport(inside);
            SetPhase(RoundPhase.Round4Boss);
        }

        // Boss & finale ───────────────────────────────────────

        private void EnterBoss()
        {
            SetDoor(_map.BossGate, true);
            _guideStep.Value = GuideStep.None;
            NotifyRpc("The Guardian awakens!", 2.5f);
            Vector2 spawn = _map.BossSpawn ? (Vector2)_map.BossSpawn.position : _map.RoomCenter(BossRoom);
            BossEncounter.RaiseRequested(spawn);
        }

        private void OnBossDefeated(Vector2 where)
        {
            _roundsCleared.Value = 4;
            if (!IsServer || _bossDefeated || _phase.Value != RoundPhase.Round4Boss) return;
            _bossDefeated = true;
            StartCoroutine(Finale(where));
        }

        private void OnRunEndedFallback(bool victory)
        {
            if (victory && IsServer && _phase.Value == RoundPhase.Round4Boss && !_bossDefeated)
                OnBossDefeated(_map.BossSpawn ? (Vector2)_map.BossSpawn.position : _map.RoomCenter(BossRoom));
        }

        private IEnumerator Finale(Vector2 bossFell)
        {
            _busy = true;
            if (_survival) _survival.ServerReviveAllForFree();
            _shards.ServerReveal(ShardRules.Abyss, bossFell);
            yield return new WaitForSeconds(Tune(t => t.ShardGlowSeconds, 1f) + ShardPickupVisual.FlySeconds + 0.5f);

            float seconds = Tune(t => t.SealAssemblySeconds, 4.5f);
            AssemblyRpc(bossFell, seconds);
            NotifyRpc("The four shards unite... the Ancient Seal is whole.", 3f);
            yield return new WaitForSeconds(seconds);

            RevealAfterBossRpc();
            int gold = _tuning ? _tuning.AltarGold : 100;
            foreach (var p in PlayerRegistry.All)
            {
                if (p.Wallet) p.Wallet.Add(Currency.Gold, gold);
                if (_relic) p.gameObject.GetComponentInParent<IItemReceiver>()?.TryReceive(_relic);
            }
            NotifyRpc("The seal is restored. The next gate awaits.", 6f);
            yield return new WaitForSeconds(2f);
            _busy = false;
            SetPhase(RoundPhase.Victory);
        }

        private void EnterVictory()
        {
            _guideStep.Value = GuideStep.None;
            BossEncounter.Cancel();
        }

        // Defeat & restart ────────────────────────────────────

        /// <summary>Server: fail the run (any phase but Victory/Defeat).</summary>
        public void ServerDefeat(string reason)
        {
            if (!IsServer || !PhaseTable.CanTransition(_phase.Value, RoundPhase.Defeat)) return;
            NotifyRpc(reason, 3f);
            SetPhase(RoundPhase.Defeat);
        }

        private void OnCoreDestroyed(SealCore core)
        {
            Debug.Log($"[Flow] Defeat trigger: Seal Core of corridor {core.CorridorId} reached 0 HP (phase {_phase.Value}).", this);
            ServerDefeat("The Seal Core has shattered!");
        }

        private void EnterDefeat()
        {
            StopAllCoroutines();
            _busy = true;
            BossEncounter.Cancel();
            foreach (var s in SpawnerRegistry.All) s.ServerStop(true);
            foreach (var p in PlayerRegistry.All) p.ServerSetControlEnabled(false);
            _guideStep.Value = GuideStep.None;
            StartCoroutine(RestartAfterDelay());
        }

        private IEnumerator RestartAfterDelay()
        {
            yield return new WaitForSeconds(Tune(t => t.RestartDelay, 4f));
            RunRestarting?.Invoke();
            s_restartPending = true;
            var sm = NetworkManager ? NetworkManager.SceneManager : null;
            if (sm != null) sm.LoadScene(gameObject.scene.name, LoadSceneMode.Single);
            else Debug.LogError("[Flow] NGO scene management is disabled; cannot reload the run scene.", this);
        }

        private void ResetPlayersForNewRun()
        {
            Vector2 start = _map.PlayerStart ? (Vector2)_map.PlayerStart.position : Vector2.zero;
            int i = 0;
            foreach (var p in PlayerRegistry.All)
            {
                p.ServerTeleport(start + new Vector2(i++ % 2 == 0 ? -0.75f : 0.75f, 0f));
                p.ServerAssignRole(PlayerRole.None);
                if (p.Health)
                {
                    if (!p.Health.IsAlive) p.Health.Revive(1f, 0f);
                    else p.Health.Heal(p.Health.Max);
                }
                if (p.Wallet)
                {
                    p.Wallet.Add(Currency.Gold, -p.Wallet.Gold);
                    p.Wallet.Add(Currency.Scrap, -p.Wallet.Scrap);
                }
                p.ServerSetControlEnabled(true);
            }
        }

        // ───────────────────────────── pillars

        private void BeginPillar(int roomId, SpawnerMode mode, Transform goal)
        {
            var pillar = SpawnerRegistry.ForRoom(roomId);
            if (pillar == null)
            {
                Debug.LogWarning($"[Flow] No IEnemySpawner for room {roomId}; using a {Tune(t => t.MissingSpawnerFallbackSeconds, 3f)}s fallback.", this);
                StartCoroutine(FallbackClear(roomId, mode));
                return;
            }
            if (_subscribed.Add(pillar))
            {
                pillar.EncounterCleared += OnEncounterCleared;
                pillar.PressureCleared += OnPressureCleared;
            }
            pillar.ServerBegin(mode, goal);
        }

        private IEnumerator FallbackClear(int roomId, SpawnerMode mode)
        {
            yield return new WaitForSeconds(Tune(t => t.MissingSpawnerFallbackSeconds, 3f));
            if (mode == SpawnerMode.RoomEncounter) RoomCleared(roomId);
            else if (mode == SpawnerMode.CorridorPressure) PressureDone(roomId);
        }

        private void StopPillar(int roomId, bool killAlive) => SpawnerRegistry.ForRoom(roomId)?.ServerStop(killAlive);

        private void PausePillar(int roomId) => SpawnerRegistry.ForRoom(roomId)?.ServerPause(Tune(t => t.PillarRestSeconds, 6f));

        private void OnEncounterCleared(IEnemySpawner s) => RoomCleared(s.RoomId);
        private void OnPressureCleared(IEnemySpawner s) => PressureDone(s.RoomId);

        private void RoomCleared(int roomId)
        {
            var phase = _phase.Value;
            if (roomId == EasyRoom && phase == RoundPhase.Round1Easy && !_busy) StartCoroutine(Round1Won());
            else if (roomId == MediumRoom && phase == RoundPhase.Round2Medium && !_room3Cleared) Room3Won();
            else if (roomId == HardRoom && phase == RoundPhase.Round3Hard && !_room4Cleared) StartCoroutine(Room4Won());
        }

        private void PressureDone(int roomId)
        {
            if (PhaseTable.IsTerminal(_phase.Value)) return;
            if (roomId == EasyRoom && _phase.Value >= RoundPhase.Round2Medium) Corridor2Defended();
            else if (roomId == MediumRoom && _corridor3Started) Corridor3Defended();
        }

        // ───────────────────────────── gates & zones

        private void SetDoor(DoorController door, bool closed)
        {
            int i = _map.IndexOf(door);
            if (i < 0 || !IsServer) return;
            ushort bit = (ushort)(1 << i);
            _doorMask.Value = closed ? (ushort)(_doorMask.Value | bit) : (ushort)(_doorMask.Value & ~bit);
        }

        private void CloseAllDoorsExcept(params DoorController[] open)
        {
            ushort mask = 0;
            for (int i = 0; i < _map.Doors.Length; i++)
                if (Array.IndexOf(open, _map.Doors[i]) < 0) mask |= (ushort)(1 << i);
            _doorMask.Value = mask;
        }

        private DoorController[] AllDoorsBut(DoorController except) =>
            Array.FindAll(_map.Doors, d => d && d != except);

        private void OnDoorMaskChanged(ushort previous, ushort value) => ApplyDoors(true);

        private void ApplyDoors(bool animate)
        {
            if (!_map) return;
            var doors = _map.Doors;
            for (int i = 0; i < doors.Length; i++)
                if (doors[i]) doors[i].SetClosed((_doorMask.Value & (1 << i)) != 0, animate);
        }

        private void OnActiveCorridorChanged(byte previous, byte value) => ApplyBuildZones(value);

        private static void ApplyBuildZones(byte corridor)
        {
            for (int id = 1; id <= 5; id++)
            {
                var zone = BuildZone.ForCorridor(id);
                if (zone) zone.SetActive(id == corridor);
            }
        }

        // ───────────────────────────── every-machine reactions

        private void OnPhaseChanged(RoundPhase previous, RoundPhase current)
        {
            GameEvents.RaisePhaseChanged(previous, current);
            if (current == RoundPhase.Victory) GameEvents.RaiseRunEnded(true);
            else if (current == RoundPhase.Defeat) GameEvents.RaiseRunEnded(false);
        }

        private void OnGuideStepChanged(GuideStep previous, GuideStep current)
        {
            if (_guide) _guide.SetStep(current);
            GuideStepChanged?.Invoke(current);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void NotifyRpc(string text, float seconds) => GameEvents.RaiseNotify(text, seconds);

        [Rpc(SendTo.ClientsAndHost)]
        private void GoldFloatRpc(Vector2 position, int gold) =>
            FXEvents.FloatText(position + Vector2.up * 1.2f, $"+{gold} gold", new Color(1f, 0.84f, 0.25f));

        /// <summary>
        /// Server: every player gets <see cref="FlowTuning.RoundClearGold"/> (default 40) in their Wallet when a round
        /// (easy, medium, hard room) is cleared, with a floating "+N gold" over each. Returns the amount (0 = none).
        /// </summary>
        private int AwardRoundClearGold()
        {
            int gold = _tuning ? _tuning.RoundClearGold : 40;
            if (!IsServer || gold <= 0) return 0;
            foreach (var p in PlayerRegistry.All)
            {
                if (p == null || !p.Wallet) continue;
                p.Wallet.Add(Currency.Gold, gold);
                GoldFloatRpc(Pos(p), gold);
            }
            return gold;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ShakeRpc(Vector2 position, float strength) => GameEvents.RaiseShake(position, strength);

        [Rpc(SendTo.ClientsAndHost)]
        private void ResonanceRpc(float seconds)
        {
            if (!_resonance || !_shards) return;
            var colors = new List<Color>(3);
            for (int i = 0; i < 3; i++) colors.Add(_shards.Definition(i) ? _shards.Definition(i).Color : Color.white);
            _resonance.Play(colors, seconds);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void AssemblyRpc(Vector2 bossFell, float seconds)
        {
            if (!_assembly || !_shards) return;
            Vector3 center = _map.RoomCenter(BossRoom);
            Vector3 altar = _map.AltarPoint ? _map.AltarPoint.position : center + Vector3.down * 6f;
            Vector3 wall = _map.ProjectionPoint ? _map.ProjectionPoint.position : center + Vector3.up * 12f;
            _assembly.Play(_shards.Definitions, bossFell, center, altar, wall, seconds);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void RevealAfterBossRpc() { if (_map) _map.RevealAfterBoss(); }

        // ───────────────────────────── helpers

        private static Vector2 Pos(IPlayerAvatar p) => p.gameObject.transform.position;
        private static bool IsAlive(IPlayerAvatar p) => p?.Health && p.Health.IsAlive;
        private bool InRoom(IPlayerAvatar p, int roomId) => _map.IsInRoom(roomId, Pos(p));

        private bool AnyIn(Func<IPlayerAvatar, bool> test)
        {
            foreach (var p in PlayerRegistry.All) if (IsAlive(p) && test(p)) return true;
            return false;
        }

        private bool AllAliveIn(int roomId)
        {
            int alive = 0;
            foreach (var p in PlayerRegistry.All)
            {
                if (!IsAlive(p)) continue;
                alive++;
                if (!InRoom(p, roomId)) return false;
            }
            return alive > 0;
        }

        /// <summary>Builder use: assign scene references.</summary>
        public void EditorSet(DungeonMap map, GuideDirector guide, ResonanceFX resonance, SealAssemblyFX assembly, Trader trader)
        {
            _map = map; _guide = guide; _resonance = resonance; _assembly = assembly; _trader = trader;
        }
    }
}
