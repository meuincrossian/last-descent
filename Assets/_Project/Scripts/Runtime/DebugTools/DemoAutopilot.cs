using System;
using System.Collections.Generic;
using LastDescent.Core;
using LastDescent.Flow;
using LastDescent.Player;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace LastDescent.DebugTools
{
    /// <summary>
    /// Demo mode (editor / dev builds, host only): drives the local player through a whole run so a
    /// newcomer can watch how the game flows. Walks along the NavMesh to the room each phase needs, fights the
    /// nearest enemy (auto-aim does the aiming), and nudges the run forward with cheats if it stalls.
    /// Toggle with F2. God mode is on while the demo runs.
    /// </summary>
    public class DemoAutopilot : MonoBehaviour, IPlayerIntent
    {
        [Tooltip("Start the demo as soon as the local player spawns.")]
        [SerializeField] private bool _runOnStart;
        [SerializeField, Min(2f)] private float _fightRange = 9f;
        [Tooltip("Seconds in one phase before the demo kills the remaining enemies.")]
        [SerializeField, Min(10f)] private float _stallKillAfter = 70f;
        [Tooltip("Seconds in one phase before the demo teleports to the next waypoint.")]
        [SerializeField, Min(10f)] private float _stallTeleportAfter = 100f;

        // Room centres along the map (y ≈ 33.5), see design/gdd/decisions.md.
        private static readonly Vector2 Room2 = new(54.5f, 33.5f), Corridor2Gate = new(79f, 33.5f),
            Room3 = new(85.5f, 33.5f), Room4 = new(116.5f, 33.5f), Trader = new(144.5f, 33.5f),
            Vestibule = new(162.5f, 33.5f), BossDoor = new(178f, 33.5f), BossRoom = new(186.5f, 33.5f);

        private readonly List<Health> _enemies = new();
        private readonly Vector3[] _corners = new Vector3[64];
        private NavMeshPath _path;
        private PlayerAvatar _avatar;
        private IPlayerIntent _previousIntent;
        private Health _target;
        private Vector2 _move, _pointer;
        private RoundPhase _phase;
        private float _phaseStart, _nextScan, _quietSince;
        private bool _active, _roomCleared;
        private int _enemyLayer, _shotIndex;
        private float _nextShot;
        [Tooltip("Save a screenshot to Logs/Demo every N seconds while the demo runs (0 = off).")]
        [SerializeField, Min(0f)] private float _shotEvery = 8f;

        /// <summary>Start the demo as soon as the local player spawns.</summary>
        public bool RunOnStart { get => _runOnStart; set => _runOnStart = value; }
        /// <summary>True while the demo is driving the local player.</summary>
        public bool Active => _active;

        #region IPlayerIntent
        public Vector2 Move => _move;
        public Vector2 PointerWorld => _pointer;
        public bool FireHeld => _target;
#pragma warning disable CS0067 // the demo never presses these buttons
        public event Action DodgePressed, GrenadePressed, SwapWeaponPressed, InteractPressed, UsePotionPressed,
            GiftGoldPressed, SendSupplyPressed, PrimaryPressed, SecondaryPressed;
        public event Action<int> SlotSelected, SlotCycled, PingPressed;
#pragma warning restore CS0067
        #endregion

        private void Awake()
        {
            _enemyLayer = Layers.Index(Layers.Enemy);
            _path = new NavMeshPath();
        }

        private void OnEnable() => GameEvents.LocalPlayerSpawned += OnLocalPlayer;
        private void OnDisable()
        {
            GameEvents.LocalPlayerSpawned -= OnLocalPlayer;
            Stop();
        }

        private void OnLocalPlayer(GameObject player)
        {
            _avatar = player.GetComponent<PlayerAvatar>();
            if (_runOnStart) Begin();
        }

        /// <summary>Start driving the local player (host only).</summary>
        public void Begin()
        {
            if (_active || !_avatar || !_avatar.IsServer) return;
            _previousIntent = _avatar.Intent;
            _avatar.SetIntent(this);
            DebugCheats.SetGodMode(true);
            _active = true;
            _phaseStart = Time.time;
            GameEvents.RaiseNotify("DEMO: the game plays itself. Press F2 to take control.", 5f);
        }

        /// <summary>Give control back to the keyboard.</summary>
        public void Stop()
        {
            if (!_active) return;
            _active = false;
            _move = Vector2.zero;
            _target = null;
            if (_avatar) _avatar.SetIntent(_previousIntent);
            DebugCheats.SetGodMode(false);
            GameEvents.RaiseNotify("DEMO off: you have control (WASD, mouse, Space, E, 1-6).", 4f);
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f2Key.wasPressedThisFrame) { if (_active) Stop(); else Begin(); }
            if (!_active || !_avatar) return;

            var run = RunDirector.Instance;
            var phase = run ? run.Phase : RoundPhase.Lobby;
            if (phase != _phase) { _phase = phase; _phaseStart = Time.time; _roomCleared = false; }
            if (phase is RoundPhase.Victory or RoundPhase.Defeat) { _move = Vector2.zero; _target = null; return; }

            Vector2 me = _avatar.transform.position;
            if (Time.time >= _nextScan) { _nextScan = Time.time + 0.4f; _target = NearestEnemy(me); }
            if (_target) _quietSince = Time.time;
            else if (Time.time - _quietSince > 3f) _roomCleared = true;

            Vector2 goal = _target ? (Vector2)_target.transform.position : Waypoint(phase);
            float stop = _target ? 3.5f : 0.6f;
            _move = Steer(me, goal, stop);
            _pointer = goal;

            // Editor only: a build's working directory is inside the app bundle (read-only on macOS).
            if (Application.isEditor && _shotEvery > 0f && Time.time >= _nextShot)
            {
                _nextShot = Time.time + _shotEvery;
                System.IO.Directory.CreateDirectory("Logs/Demo");
                ScreenCapture.CaptureScreenshot($"Logs/Demo/{_shotIndex++:000}_{phase}.png");
            }

            float stalled = Time.time - _phaseStart;
            if (stalled > _stallKillAfter) DebugCheats.KillAllEnemies();
            if (stalled > _stallTeleportAfter) { _avatar.ServerTeleport(Waypoint(phase)); _phaseStart = Time.time - _stallKillAfter; }
        }

        // Where the local player should be in each phase (it becomes the Attacker by crossing corridor 2 first).
        private Vector2 Waypoint(RoundPhase phase) => phase switch
        {
            RoundPhase.Lobby or RoundPhase.Round1Easy => Room2,
            RoundPhase.RoleSplit => Corridor2Gate,
            RoundPhase.Round2Medium => _roomCleared ? Room4 : Room3,
            RoundPhase.Round3Hard => Room4,
            RoundPhase.Reunion => Trader,
            RoundPhase.Trader => Vestibule,
            RoundPhase.BossVestibule => BossDoor,
            _ => BossRoom,
        };

        private Health NearestEnemy(Vector2 me)
        {
            Health best = null;
            float bestSq = _fightRange * _fightRange;
            foreach (var h in FindObjectsByType<Health>(FindObjectsSortMode.None))
            {
                if (!h.IsAlive || h.gameObject.layer != _enemyLayer) continue;
                float d = ((Vector2)h.transform.position - me).sqrMagnitude;
                if (d < bestSq) { bestSq = d; best = h; }
            }
            return best;
        }

        // Follow the NavMesh path when there is one, else walk straight.
        private Vector2 Steer(Vector2 from, Vector2 to, float stopDistance)
        {
            if ((to - from).sqrMagnitude <= stopDistance * stopDistance) return Vector2.zero;
            Vector2 next = to;
            if (NavMesh.SamplePosition(from, out var a, 2f, NavMesh.AllAreas)
                && NavMesh.SamplePosition(to, out var b, 3f, NavMesh.AllAreas)
                && NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, _path))
            {
                int n = _path.GetCornersNonAlloc(_corners);
                for (int i = 1; i < n; i++)
                {
                    if (((Vector2)_corners[i] - from).sqrMagnitude > 0.25f) { next = _corners[i]; break; }
                }
            }
            return (next - from).normalized;
        }
    }
}
