using System;
using System.Collections;
using System.Collections.Generic;
using AncientDungeon;
using LastDescent.Core;
using LastDescent.FX;
using PrimeTween;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Random = System.Random;

namespace LastDescent.Enemies
{
    /// <summary>
    /// Spawn pillar of a room (or a boss-room pylon). Flow / Boss drive it through <see cref="IEnemySpawner"/>.
    /// The server runs a <see cref="SpawnProgram"/> for the chosen <see cref="SpawnerMode"/>; each spawn shows a
    /// floor telegraph on every machine, flares the pillar light, then spawns the networked enemy.
    /// </summary>
    public class EnemySpawnPillar : NetworkBehaviour, IEnemySpawner
    {
        [Tooltip("Matches RoomController.roomId (2 easy, 3 medium, 4 hard, 6 boss).")]
        [SerializeField] private int _roomId;

        [Header("Data")]
        [SerializeField] private EncounterDefinition _encounter;
        [SerializeField] private CorridorPressureDefinition _pressure;
        [SerializeField] private BossPylonDefinition _bossPylon;
        [Tooltip("0 = new random seed every run.")]
        [SerializeField] private int _seed;

        [Header("Spawn points")]
        [Tooltip("Explicit points (e.g. the scene's EnemySpawn_rX_N). Empty = child transforms, else a ring.")]
        [SerializeField] private Transform[] _spawnPoints = Array.Empty<Transform>();
        [SerializeField, Min(0.5f)] private float _ringRadius = 2.5f;
        [SerializeField, Min(1)] private int _ringCount = 6;
        [SerializeField, Min(0f)] private float _jitter = 0.25f;

        [Header("Feedback")]
        [SerializeField] private SpawnTelegraph _telegraphPrefab;
        [SerializeField, Min(0f)] private float _telegraphTime = 0.6f;
        [Tooltip("Pillar rune light. Uses FlickerLight2D.boost when present, else the Light2D intensity.")]
        [SerializeField] private Light2D _light;
        [SerializeField, Min(1f)] private float _flareBoost = 3f;

        private readonly List<Enemy> _alive = new();
        private readonly List<EnemyDefinition> _requests = new();
        private readonly List<Vector2> _points = new();
        private SpawnProgram _program;
        private SpawnerMode _mode;
        private Transform _goal;
        private Random _rng;
        private float _pausedUntil;
        private int _pending;
        private int _level;
        private int _lastPoint = -1;
        private bool _running;
        private float _baseIntensity = -1f;

        /// <inheritdoc/>
        public int RoomId => _roomId;
        /// <inheritdoc/>
        public bool IsRunning => _running;
        /// <inheritdoc/>
        public int AliveCount => _alive.Count + _pending;
        /// <summary>Current mode (valid while running).</summary>
        public SpawnerMode Mode => _mode;
        /// <summary>True while resting after <see cref="ServerPause"/>.</summary>
        public bool IsPaused => Time.time < _pausedUntil;
        /// <summary>Boss pylon pressure level.</summary>
        public int PressureLevel => _level;

        /// <inheritdoc/>
        public event Action<IEnemySpawner> EncounterCleared;
        /// <inheritdoc/>
        public event Action<IEnemySpawner> PressureCleared;
        /// <summary>Server: an enemy was spawned.</summary>
        public event Action<Enemy> EnemySpawned;

        private Sequence _flare;

        private void OnEnable() => SpawnerRegistry.Register(this);
        private void OnDisable() => SpawnerRegistry.Unregister(this);

        /// <inheritdoc/>
        public void ServerBegin(SpawnerMode mode, Transform goal)
        {
            if (!IsServer) return;
            StopProgram();
            _mode = mode;
            _goal = goal;
            _rng ??= new Random(_seed != 0 ? _seed ^ _roomId : Environment.TickCount ^ (_roomId * 7919));
            _program = CreateProgram(mode);
            if (_program == null)
            {
                Debug.LogWarning($"[LD] {name}: no data assigned for {mode}.", this);
                return;
            }
            if (_program is BossPylonProgram pylon) pylon.SetLevel(_level);
            _running = true;
        }

        /// <inheritdoc/>
        public void ServerPause(float seconds)
        {
            if (!IsServer) return;
            _pausedUntil = Mathf.Max(_pausedUntil, Time.time + seconds);
        }

        /// <inheritdoc/>
        public void ServerStop(bool killAlive)
        {
            if (!IsServer) return;
            StopProgram();
            if (!killAlive) return;
            foreach (var e in _alive.ToArray()) if (e) e.ServerKillSilently();
        }

        /// <summary>Server: boss pylon pressure (0 = base; Boss raises it at 30 s). Faster, bigger bursts.</summary>
        public void SetPressure(int level)
        {
            _level = Mathf.Max(0, level);
            if (_program is BossPylonProgram pylon) pylon.SetLevel(_level);
        }

        /// <inheritdoc/>
        public void ServerSetPressure(int level)
        {
            if (IsServer) SetPressure(level);
        }

        /// <inheritdoc/>
        public void ServerBurst(int count)
        {
            if (!IsServer || !_running) return;
            var pool = _bossPylon ? _bossPylon.Pool : null;
            if (pool == null || pool.Count == 0) return;
            for (int i = 0; i < count; i++)
            {
                var entry = WeightedRandom.Pick(pool, e => e.Weight, _rng);
                if (entry != null && entry.Enemy) StartCoroutine(SpawnRoutine(entry.Enemy, NextSpawnPosition()));
            }
        }

        private SpawnProgram CreateProgram(SpawnerMode mode) => mode switch
        {
            SpawnerMode.RoomEncounter when _encounter => RoomEncounterProgram.FromDefinition(_encounter, _rng),
            SpawnerMode.CorridorPressure when _pressure => new TrickleProgram(_pressure.Pool, _pressure.Trickle, _rng),
            SpawnerMode.BossPylon when _bossPylon => BossPylonProgram.FromDefinition(_bossPylon, _rng),
            _ => null,
        };

        private void StopProgram()
        {
            _running = false;
            _program = null;
            _pending = 0;
            StopAllCoroutines();
        }

        private void Update()
        {
            if (!IsServer || !_running || _program == null) return;
            if (!IsPaused)
            {
                _program.Tick(Time.deltaTime, AliveCount, _requests);
                foreach (var def in _requests) StartCoroutine(SpawnRoutine(def, NextSpawnPosition()));
                _requests.Clear();
            }
            if (_program.IsComplete && AliveCount == 0) Finish();
        }

        private void Finish()
        {
            var mode = _mode;
            _running = false;
            _program = null;
            if (mode == SpawnerMode.RoomEncounter) EncounterCleared?.Invoke(this);
            else if (mode == SpawnerMode.CorridorPressure) PressureCleared?.Invoke(this);
        }

        private IEnumerator SpawnRoutine(EnemyDefinition def, Vector2 position)
        {
            _pending++;
            SpawnFxRpc(position);
            yield return new WaitForSeconds(_telegraphTime);
            _pending--;
            if (!_running || !def || !def.Prefab) yield break;
            // The session may have ended during the telegraph (leaving the room, test teardown).
            if (!IsSpawned || !NetworkManager || !NetworkManager.IsListening || !NetworkManager.IsServer) yield break;
            var go = Instantiate(def.Prefab, position, Quaternion.identity);
            var enemy = go.GetComponent<Enemy>();
            if (!enemy) { Debug.LogError($"[LD] {def.name} prefab has no Enemy.", def); Destroy(go); yield break; }
            enemy.Configure(_mode, _goal, _rng.Next(1, int.MaxValue));
            enemy.ServerDied += OnEnemyDied;
            _alive.Add(enemy);
            enemy.NetworkObject.Spawn(true);
            EnemySpawned?.Invoke(enemy);
        }

        private void OnEnemyDied(Enemy enemy)
        {
            enemy.ServerDied -= OnEnemyDied;
            _alive.Remove(enemy);
        }

        private Vector2 NextSpawnPosition()
        {
            BuildPoints();
            int i = _rng.Next(_points.Count);
            if (_points.Count > 1 && i == _lastPoint) i = (i + 1) % _points.Count;
            _lastPoint = i;
            var j = new Vector2((float)_rng.NextDouble() - 0.5f, (float)_rng.NextDouble() - 0.5f) * (2f * _jitter);
            return _points[i] + j;
        }

        private void BuildPoints()
        {
            _points.Clear();
            foreach (var t in _spawnPoints) if (t) _points.Add(t.position);
            if (_points.Count == 0)
                foreach (Transform child in transform)
                    if (!child.GetComponent<Light2D>()) _points.Add(child.position);
            if (_points.Count > 0) return;
            for (int i = 0; i < _ringCount; i++)
            {
                float a = i * Mathf.PI * 2f / _ringCount;
                _points.Add((Vector2)transform.position + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * _ringRadius);
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void SpawnFxRpc(Vector2 position)
        {
            FXEvents.PixelFx(PixelFxId.SpawnPortal, position, default, 0.5f);
            if (_telegraphPrefab)
            {
                var t = PoolRegistry.Get(_telegraphPrefab, position, Quaternion.identity);
                if (t) t.Play(_telegraphTime);
            }
            Flare();
        }

        private void Flare()
        {
            if (!_light) return;
            _flare.Stop(); // stop the whole sequence; its child tweens may not be stopped one by one
            var flicker = _light.GetComponent<FlickerLight2D>();
            if (flicker)
            {
                _flare = Sequence.Create()
                    .Chain(Tween.Custom(flicker, 1f, _flareBoost, 0.3f, (f, v) => f.boost = v))
                    .Chain(Tween.Custom(flicker, _flareBoost, 1f, 1.5f, (f, v) => f.boost = v));
                return;
            }
            if (_baseIntensity < 0f) _baseIntensity = _light.intensity;
            _flare = Sequence.Create()
                .Chain(Tween.Custom(_light, _baseIntensity, _baseIntensity * _flareBoost, 0.3f, (l, v) => l.intensity = v))
                .Chain(Tween.Custom(_light, _baseIntensity * _flareBoost, _baseIntensity, 1.5f, (l, v) => l.intensity = v));
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.7f, 0.3f, 1f, 0.6f);
            BuildPoints();
            foreach (var p in _points) Gizmos.DrawWireSphere(p, 0.3f);
        }
    }
}
