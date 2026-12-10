using System;
using LastDescent.Core;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace LastDescent.Boss
{
    /// <summary>
    /// One of the four pylons around the Guardian. While standing it feeds one quarter of the boss armor
    /// (the slice lives in the Guardian's <see cref="BossArmorPool"/>) and drives an <see cref="IEnemySpawner"/>
    /// on the same object in <see cref="SpawnerMode.BossPylon"/> mode. Destroyed pylons stop spawning, kill their
    /// minions and stay as dark rubble.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class ArmorPylon : NetworkBehaviour, IAimPriority
    {
        /// <summary>Pylon lifecycle.</summary>
        public enum PylonState : byte { Dormant = 0, Active = 1, Destroyed = 2 }

        [Tooltip("What the energy tether points at (the Guardian). Set by BossSceneWiring.")]
        [SerializeField] private Transform _tetherTarget;
        [SerializeField] private LineRenderer _tether;
        [SerializeField] private Light2D _glow;
        [SerializeField] private SpriteRenderer[] _tintedParts = Array.Empty<SpriteRenderer>();
        [SerializeField] private Animator _animator;
        [SerializeField] private ShockwaveFx _breakFx;
        [SerializeField] private Color _activeTint = new(0.8f, 0.6f, 1f, 1f);
        [SerializeField] private Color _destroyedTint = new(0.3f, 0.25f, 0.35f, 1f);
        [SerializeField, Range(0f, 1f)] private float _breakShake = 0.9f;
        [Tooltip("Height of the tether start above the pivot.")]
        [SerializeField] private float _tetherHeight = 2.2f;

        private readonly NetworkVariable<PylonState> _state = new(PylonState.Dormant);
        private Health _health;
        private IEnemySpawner _spawner;
        private bool _spawning;

        /// <summary>Server: raised once when this pylon is destroyed.</summary>
        public event Action<ArmorPylon> Destroyed;

        /// <summary>Hit points.</summary>
        public Health Health => _health;
        /// <summary>Current state.</summary>
        public PylonState State => _state.Value;
        /// <summary>True while it still feeds armor.</summary>
        public bool IsActive => _state.Value == PylonState.Active;
        /// <inheritdoc/>
        public int AimPriority => IsActive ? 1 : 0;
        /// <summary>Armor slice index assigned by the Guardian.</summary>
        public int Slot { get; private set; } = -1;

        private void Awake()
        {
            _health = GetComponent<Health>();
            _spawner = GetComponent<IEnemySpawner>();
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            _health.Died += OnDied;
            _state.OnValueChanged += OnStateChanged;
            if (IsServer) _health.CanBeDamaged = _ => _state.Value == PylonState.Active;
            ApplyLook(_state.Value);
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            _health.Died -= OnDied;
            _state.OnValueChanged -= OnStateChanged;
        }

        /// <summary>Server: the fight started. Become damageable and feed armor slice <paramref name="slot"/>.</summary>
        public void ServerActivate(int slot, float maxHealth, Transform tetherTarget)
        {
            if (!IsServer) return;
            Slot = slot;
            if (tetherTarget) _tetherTarget = tetherTarget;
            _health.SetMax(maxHealth);
            _state.Value = PylonState.Active;
        }

        /// <summary>Server: 10 s mark — start trickling minions.</summary>
        public void ServerBeginSpawning()
        {
            if (!IsServer || !IsActive || _spawner == null) return;
            _spawner.ServerBegin(SpawnerMode.BossPylon, null);
            _spawning = true;
        }

        /// <summary>Server: 30 s mark — raise the spawner's pressure (faster, bigger bursts).</summary>
        public void ServerEscalate()
        {
            if (!IsServer || !IsActive || _spawner == null) return;
            if (!_spawning) { _spawner.ServerBegin(SpawnerMode.BossPylon, null); _spawning = true; }
            _spawner.ServerSetPressure(1);
        }

        /// <summary>Server: Summon Pulse — an immediate extra wave of <paramref name="count"/> minions.</summary>
        public void ServerBurst(int count = 2)
        {
            if (!IsServer || !IsActive) return;
            if (_spawner != null)
            {
                if (!_spawning) { _spawner.ServerBegin(SpawnerMode.BossPylon, null); _spawning = true; }
                _spawner.ServerBurst(count);
            }
            PulseClientRpc();
        }

        /// <summary>Server: break this pylon now (the boss lost another 25% of its HP).</summary>
        public void ServerBreak()
        {
            if (IsServer && IsActive) _health.Kill();
        }

        /// <summary>Server: stop for good (boss died). Kills this pylon's minions.</summary>
        public void ServerShutdown()
        {
            if (!IsServer) return;
            _spawner?.ServerStop(true);
            _spawning = false;
            if (_state.Value == PylonState.Active) _state.Value = PylonState.Dormant;
        }

        private void OnDied(Health _)
        {
            // Every machine: big FX + shake. Server: gameplay.
            var pos = (Vector2)transform.position + Vector2.up;
            LastDescent.FX.FXEvents.PixelFxRadius(LastDescent.FX.PixelFxId.Implosion, pos, 2.5f);
            if (_breakFx)
            {
                var fx = PoolRegistry.Get(_breakFx, pos, Quaternion.identity);
                if (fx) fx.Play(pos, 4f);
            }
            GameEvents.RaiseShake(pos, _breakShake);
            if (!IsServer) return;
            _spawner?.ServerStop(true);
            _spawning = false;
            _state.Value = PylonState.Destroyed;
            Destroyed?.Invoke(this);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void PulseClientRpc()
        {
            if (!_breakFx) return;
            var pos = (Vector2)transform.position + Vector2.up;
            var fx = PoolRegistry.Get(_breakFx, pos, Quaternion.identity);
            if (fx) fx.Play(pos, 2f, new Color(0.9f, 0.3f, 0.5f, 0.8f));
        }

        private void OnStateChanged(PylonState previous, PylonState next) => ApplyLook(next);

        private void ApplyLook(PylonState state)
        {
            bool active = state == PylonState.Active;
            if (_tether) _tether.enabled = active && _tetherTarget;
            if (_glow) _glow.enabled = active;
            if (_animator) _animator.enabled = state != PylonState.Destroyed;
            var tint = state == PylonState.Destroyed ? _destroyedTint : _activeTint;
            foreach (var r in _tintedParts) if (r) r.color = tint;
        }

        private void LateUpdate()
        {
            if (!_tether || !_tether.enabled || !_tetherTarget) return;
            _tether.positionCount = 2;
            _tether.SetPosition(0, transform.position + Vector3.up * _tetherHeight);
            _tether.SetPosition(1, _tetherTarget.position + Vector3.up * 1.5f);
            var c = _tether.startColor;
            c.a = 0.35f + 0.25f * Mathf.Sin(Time.time * 6f + transform.position.x);
            _tether.startColor = c;
            _tether.endColor = c;
        }

        /// <summary>True while its spawner was told to run (diagnostics).</summary>
        public bool IsSpawning => _spawning && _spawner != null && _spawner.IsRunning;
    }
}
