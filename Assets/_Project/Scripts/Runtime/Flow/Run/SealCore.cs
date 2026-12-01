using System;
using System.Collections.Generic;
using LastDescent.Core;
using PrimeTween;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Flow
{
    /// <summary>
    /// The corridor's Seal Core the Defender protects. Team.Player <see cref="Health"/> on the Player layer so
    /// corridor enemies attack it. Only damageable while active; destroyed = Defeat (reported to the director).
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class SealCore : NetworkBehaviour
    {
        private static readonly List<SealCore> _all = new();

        [Tooltip("Corridor id (matches DoorController.corridorId).")]
        [SerializeField] private int _corridorId = 2;
        [SerializeField] private SpriteRenderer _body;
        [SerializeField] private Behaviour _light;
        [SerializeField] private Collider2D _collider;
        [SerializeField] private Color _inactiveTint = new(0.45f, 0.45f, 0.55f, 1f);

        private readonly NetworkVariable<bool> _active = new();
        private Health _health;

        /// <summary>Corridor id.</summary>
        public int CorridorId => _corridorId;
        /// <summary>True while it is the defended target.</summary>
        public bool IsActive => IsSpawned && _active.Value;
        /// <summary>Hit points.</summary>
        public Health Health => _health;
        /// <summary>Server: an active core was destroyed. Arg: the core.</summary>
        public static event Action<SealCore> Destroyed;

        /// <summary>Core of corridor <paramref name="corridorId"/>, or null.</summary>
        public static SealCore ForCorridor(int corridorId)
        {
            foreach (var c in _all) if (c && c._corridorId == corridorId) return c;
            return null;
        }

        private void Awake()
        {
            _health = GetComponent<Health>();
            if (!_collider) _collider = GetComponent<Collider2D>();
        }

        private void OnEnable() => _all.Add(this);
        private void OnDisable() => _all.Remove(this);

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            _health.CanBeDamaged = _ => _active.Value;
            _health.Changed += OnHealthChanged;
            _health.Died += OnDied;
            _active.OnValueChanged += OnActiveChanged;
            ApplyVisual(_active.Value, false);
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            _health.Changed -= OnHealthChanged;
            _health.Died -= OnDied;
            _active.OnValueChanged -= OnActiveChanged;
        }

        /// <summary>Server: make this the defended target (or retire it).</summary>
        public void ServerSetActive(bool active)
        {
            if (IsServer && IsSpawned) _active.Value = active;
        }

        private void OnActiveChanged(bool previous, bool value)
        {
            ApplyVisual(value, true);
            if (value) GameEvents.RaiseSealCoreChanged(_health.Current, _health.Max);
        }

        private void OnHealthChanged(float current, float max)
        {
            if (_active.Value) GameEvents.RaiseSealCoreChanged(current, max);
        }

        private void OnDied(Health _)
        {
            if (_body) Tween.Scale(_body.transform, 0f, 0.4f, Ease.InBack);
            if (IsServer && _active.Value) Destroyed?.Invoke(this);
        }

        private void ApplyVisual(bool active, bool animate)
        {
            if (_collider) _collider.enabled = active;
            if (_light) _light.enabled = active;
            if (!_body) return;
            _body.color = active ? Color.white : _inactiveTint;
            if (animate && active) Tween.PunchScale(_body.transform, Vector3.one * 0.3f, 0.4f);
        }
    }
}
