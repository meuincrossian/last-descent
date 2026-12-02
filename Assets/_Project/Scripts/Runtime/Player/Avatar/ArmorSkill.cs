using LastDescent.Core;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>
    /// The Defender's Shift skill (HUD design): a virtual armor for <see cref="_duration"/> seconds (5 s) that soaks
    /// up to <see cref="_absorbFraction"/> of max HP of incoming damage, then recharges for <see cref="_cooldown"/>
    /// seconds (6 s). The owner asks, the server applies it through <see cref="Health.ModifyIncoming"/>.
    /// </summary>
    public class ArmorSkill : PlayerAbility, IPlayerSkill
    {
        [SerializeField, Min(0.1f)] private float _duration = 5f;
        [SerializeField, Min(0.1f)] private float _cooldown = 6f;
        [Tooltip("Damage the armor can soak, as a fraction of max HP.")]
        [SerializeField, Range(0.05f, 2f)] private float _absorbFraction = 0.5f;
        [SerializeField] private Color _tint = new(0.45f, 0.9f, 1f, 1f);

        private readonly NetworkVariable<bool> _active = new();
        private float _endsAt, _readyAt, _shield;
        private SpriteRenderer[] _renderers;

        /// <inheritdoc/>
        public string SkillName => "Armor";
        /// <inheritdoc/>
        public bool IsCurrent => Avatar && Avatar.Role == PlayerRole.Defender;
        /// <inheritdoc/>
        public bool IsActive => _active.Value;
        /// <inheritdoc/>
        public float CooldownRemaining => Mathf.Max(0f, _readyAt - Time.time);
        /// <inheritdoc/>
        public float CooldownDuration => _cooldown;

        /// <inheritdoc/>
        protected override void Awake()
        {
            base.Awake();
            _renderers = GetComponentsInChildren<SpriteRenderer>(true);
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            _active.OnValueChanged += OnActiveChanged;
            if (IsServer) Avatar.Health.ModifyIncoming = Absorb;
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();
            _active.OnValueChanged -= OnActiveChanged;
            if (IsServer && Avatar.Health.ModifyIncoming == Absorb) Avatar.Health.ModifyIncoming = null;
        }

        /// <inheritdoc/>
        protected override void Bind(IPlayerIntent intent) => intent.DodgePressed += OnShift;
        /// <inheritdoc/>
        protected override void Unbind(IPlayerIntent intent) => intent.DodgePressed -= OnShift;

        private void OnShift()
        {
            if (!IsCurrent || !Avatar.CanAct || Time.time < _readyAt) return;
            _readyAt = Time.time + _cooldown + _duration; // the recharge starts when the armor ends
            ActivateRpc();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ActivateRpc()
        {
            if (!IsCurrent || _active.Value) return;
            _shield = Avatar.Health.Max * _absorbFraction;
            _endsAt = Time.time + _duration;
            _active.Value = true;
        }

        private void Update()
        {
            if (IsServer && _active.Value && (Time.time >= _endsAt || _shield <= 0f)) _active.Value = false;
        }

        // Server: the armor eats damage first.
        private float Absorb(DamageInfo info)
        {
            if (!_active.Value) return info.Amount;
            float soaked = Mathf.Min(_shield, info.Amount);
            _shield -= soaked;
            return info.Amount - soaked;
        }

        private void OnActiveChanged(bool previous, bool value)
        {
            foreach (var r in _renderers) if (r) r.color = value ? _tint : Color.white;
            if (value) GameEvents.RaiseShake(transform.position, 0.15f);
        }
    }
}
