using System;
using LastDescent.Core;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>
    /// Moves the player with a Dynamic <see cref="Rigidbody2D"/> (<c>linearVelocity</c> + acceleration) on the
    /// driver machine; NetworkTransform (owner authority) replicates the position.
    /// Shift = the Attacker's skill "Dash" (HUD design: short dash, cooldown <see cref="PlayerMovementSettings.DodgeCooldown"/>,
    /// 4 s) with i-frames hooked into <see cref="Health.CanBeDamaged"/> on the server. Before the role split both
    /// players dash; the Defender's Shift is <see cref="ArmorSkill"/> instead.
    /// Slows/roots from <see cref="StatusEffects"/> are applied on the server and mirrored to the owner.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerMotor : PlayerAbility, IPlayerSkill
    {
        [SerializeField] private PlayerMovementSettings _settings;

        private readonly NetworkVariable<bool> _dodging = new(false,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<float> _serverSpeedMultiplier = new(1f);

        private Rigidbody2D _body;
        private Vector2 _dodgeDirection;
        private float _dodgeEndsAt, _iFramesEndAt, _nextDodgeAt;

        /// <summary>Last non-zero movement direction (fallback aim/facing).</summary>
        public Vector2 LastMoveDirection { get; private set; } = Vector2.down;
        /// <summary>True while the dodge i-frames are active (synced).</summary>
        public bool IsDodging => _dodging.Value;
        /// <summary>Movement data.</summary>
        public PlayerMovementSettings Settings => _settings;
        /// <summary>Raised on every machine when a roll starts.</summary>
        public event Action DodgeStarted;

        /// <inheritdoc/>
        public string SkillName => "Dash";
        /// <inheritdoc/>
        public bool IsCurrent => Avatar && Avatar.Role != PlayerRole.Defender;
        /// <inheritdoc/>
        public bool IsActive => _dodging.Value;
        /// <inheritdoc/>
        public float CooldownRemaining => Mathf.Max(0f, _nextDodgeAt - Time.time);
        /// <inheritdoc/>
        public float CooldownDuration => _settings ? _settings.DodgeCooldown : 0f;

        /// <inheritdoc/>
        protected override void Awake()
        {
            base.Awake();
            _body = GetComponent<Rigidbody2D>();
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            _dodging.OnValueChanged += OnDodgingChanged;
            Avatar.Health.Damaged += OnDamaged;
            if (IsServer) Avatar.Health.CanBeDamaged = CanBeDamaged;
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();
            _dodging.OnValueChanged -= OnDodgingChanged;
            Avatar.Health.Damaged -= OnDamaged;
            if (IsServer) Avatar.Health.CanBeDamaged = null;
        }

        /// <inheritdoc/>
        protected override void Bind(IPlayerIntent intent) => intent.DodgePressed += OnDodgePressed;
        /// <inheritdoc/>
        protected override void Unbind(IPlayerIntent intent) => intent.DodgePressed -= OnDodgePressed;

        private bool CanBeDamaged(DamageInfo info) => !_dodging.Value;

        /// <summary>Current speed multiplier from slows/roots (local and server-mirrored).</summary>
        public float SpeedMultiplier
        {
            get
            {
                float local = Avatar.Status ? Avatar.Status.SpeedMultiplier : 1f;
                return Mathf.Min(local, IsSpawned ? _serverSpeedMultiplier.Value : 1f);
            }
        }

        private void FixedUpdate()
        {
            if (!IsSpawned || !_settings) return;
            if (IsServer && Avatar.Status)
            {
                float m = Avatar.Status.SpeedMultiplier;
                if (!Mathf.Approximately(m, _serverSpeedMultiplier.Value)) _serverSpeedMultiplier.Value = m;
            }
            if (!Avatar.IsDriver) return;

            float now = Time.time;
            if (_dodging.Value && now >= _iFramesEndAt) _dodging.Value = false;

            if (now < _dodgeEndsAt)
            {
                _body.linearVelocity = _dodgeDirection * _settings.DodgeSpeed;
                return;
            }

            Vector2 move = Avatar.CanAct && Intent != null ? Intent.Move : Vector2.zero;
            if (move.sqrMagnitude > 0.01f) LastMoveDirection = move.normalized;
            Vector2 target = move * (_settings.MoveSpeed * SpeedMultiplier);
            _body.linearVelocity = Vector2.MoveTowards(_body.linearVelocity, target, _settings.Acceleration * Time.fixedDeltaTime);
        }

        private void OnDodgePressed()
        {
            float now = Time.time;
            if (!_settings || !Avatar.CanAct || !IsCurrent || now < _nextDodgeAt || SpeedMultiplier <= 0f) return;
            Vector2 dir = Intent != null && Intent.Move.sqrMagnitude > 0.01f ? Intent.Move.normalized : LastMoveDirection;
            _dodgeDirection = dir;
            _dodgeEndsAt = now + _settings.DodgeDuration;
            _iFramesEndAt = now + _settings.DodgeIFrames;
            _nextDodgeAt = now + _settings.DodgeCooldown;
            _dodging.Value = true;
        }

        private void OnDodgingChanged(bool previous, bool value)
        {
            if (value) DodgeStarted?.Invoke();
        }

        private void OnDamaged(Health h, DamageInfo info)
        {
            // Health applies knockback on the server; a client-owned body is kinematic there, so the owner applies it.
            if (IsOwner && !IsServer && info.Knockback > 0f && _body.bodyType == RigidbodyType2D.Dynamic)
                _body.AddForce(info.Direction * info.Knockback, ForceMode2D.Impulse);
        }
    }
}
