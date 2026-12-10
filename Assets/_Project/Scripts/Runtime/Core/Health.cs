using System;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Core
{
    /// <summary>
    /// Networked hit points for players, enemies, the boss, pylons and the seal core.
    /// Only the server changes HP; every client gets the events through NetworkVariable
    /// callbacks and a hit RPC (for FX).
    /// </summary>
    [DisallowMultipleComponent]
    public class Health : NetworkBehaviour, IDamageable
    {
        [Tooltip("Damage per point when a map hazard calls TakeDamage(int) (spikes deal 1 point per hit).")]
        [SerializeField, Min(0f)] private float _hazardDamageScale = 8f;
        [SerializeField] private Team _team = Team.Enemy;
        [SerializeField, Min(1f)] private float _maxHealth = 100f;
        [Tooltip("Seconds of invulnerability after taking a hit (players use this, enemies keep 0).")]
        [SerializeField, Min(0f)] private float _invulnerableAfterHit;
        [Tooltip("Multiplies incoming knockback (0 = immovable, e.g. boss, pylon).")]
        [SerializeField, Min(0f)] private float _knockbackScale = 1f;

        private readonly NetworkVariable<float> _current = new(100f);
        private readonly NetworkVariable<float> _max = new(100f);
        private float _invulnerableUntil;
        private Rigidbody2D _body;

        /// <summary>Raised on every machine when HP drops. Args: this, the hit.</summary>
        public event Action<Health, DamageInfo> Damaged;
        /// <summary>Raised on every machine when HP rises. Args: this, amount.</summary>
        public event Action<Health, float> Healed;
        /// <summary>Raised on every machine once when HP reaches 0.</summary>
        public event Action<Health> Died;
        /// <summary>Raised on every machine when a dead entity is revived.</summary>
        public event Action<Health> Revived;
        /// <summary>Raised on every machine when current or max HP changes. Args: current, max.</summary>
        public event Action<float, float> Changed;

        /// <inheritdoc/>
        public Team Team => _team;
        /// <inheritdoc/>
        public bool IsAlive => Current > 0f;
        /// <summary>Current HP.</summary>
        public float Current => IsSpawned ? _current.Value : _maxHealth;
        /// <summary>Max HP.</summary>
        public float Max => IsSpawned ? _max.Value : _maxHealth;
        /// <summary>Current / Max, 0..1.</summary>
        public float Fraction => Max > 0f ? Current / Max : 0f;
        /// <summary>Server-side gate: extra rules (armor, i-frames from dodge) can block damage.</summary>
        public Func<DamageInfo, bool> CanBeDamaged { get; set; }
        /// <summary>Server-side modifier applied to incoming damage (armor, buffs). Returns the final amount.</summary>
        public Func<DamageInfo, float> ModifyIncoming { get; set; }

        private void Awake() => _body = GetComponent<Rigidbody2D>();

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                _max.Value = _maxHealth;
                _current.Value = _maxHealth;
            }
            _current.OnValueChanged += OnCurrentChanged;
            _max.OnValueChanged += OnMaxChanged;
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            _current.OnValueChanged -= OnCurrentChanged;
            _max.OnValueChanged -= OnMaxChanged;
        }

        /// <summary>Server: set a new max (e.g. from EnemyData) and optionally refill.</summary>
        public void SetMax(float max, bool refill = true)
        {
            _maxHealth = Mathf.Max(1f, max);
            if (!IsServer || !IsSpawned) return;
            _max.Value = _maxHealth;
            if (refill) _current.Value = _maxHealth;
            else _current.Value = Mathf.Min(_current.Value, _maxHealth);
        }

        /// <summary>
        /// Server: set current and max HP directly, with no hit or heal events (a teammate who rejoins mid-run gets
        /// their HP back). Current is kept at 1 or more, so this never kills.
        /// </summary>
        public void ServerRestore(float current, float max)
        {
            if (!IsServer || !IsSpawned) return;
            _maxHealth = Mathf.Max(1f, max);
            _max.Value = _maxHealth;
            _current.Value = Mathf.Clamp(current, 1f, _maxHealth);
        }

        /// <inheritdoc/>
        public void ApplyDamage(in DamageInfo info)
        {
            if (!IsServer || !IsAlive || info.Amount <= 0f) return;
            if (info.SourceTeam == _team && _team != Team.Neutral) return;
            if (Time.time < _invulnerableUntil) return;
            if (CanBeDamaged != null && !CanBeDamaged(info)) return;

            float amount = ModifyIncoming?.Invoke(info) ?? info.Amount;
            if (amount <= 0f) return;

            _invulnerableUntil = Time.time + _invulnerableAfterHit;
            _current.Value = Mathf.Max(0f, _current.Value - amount);

            if (_body && info.Knockback > 0f && _knockbackScale > 0f && _body.bodyType == RigidbodyType2D.Dynamic)
                _body.AddForce(info.Direction * info.Knockback * _knockbackScale, ForceMode2D.Impulse);

            var sent = info;
            sent.Amount = amount;
            HitClientRpc(sent);
        }

        /// <summary>
        /// Map hazards from the AncientDungeon pack (e.g. SpikeTrap) send <c>TakeDamage(int)</c> by SendMessage on every
        /// machine; only the server applies it, scaled by <see cref="_hazardDamageScale"/> (the pack uses 1-point hits).
        /// </summary>
        public void TakeDamage(int amount) =>
            ApplyDamage(new DamageInfo(amount * _hazardDamageScale, Vector2.zero, Team.Neutral));

        /// <summary>Server: restore HP (clamped to max).</summary>
        public void Heal(float amount)
        {
            if (!IsServer || !IsAlive || amount <= 0f) return;
            float before = _current.Value;
            _current.Value = Mathf.Min(_max.Value, before + amount);
            float gained = _current.Value - before;
            if (gained > 0f) HealedClientRpc(gained);
        }

        /// <summary>Server: kill outright (falls, cutscene).</summary>
        public void Kill()
        {
            if (IsServer && IsAlive) _current.Value = 0f;
        }

        /// <summary>Server: bring back a dead entity. <paramref name="maxHealthPenalty"/> permanently lowers max HP (0.2 = -20%).</summary>
        public void Revive(float healthFraction, float maxHealthPenalty = 0f)
        {
            if (!IsServer || IsAlive) return;
            _max.Value = Mathf.Max(1f, _max.Value * (1f - Mathf.Clamp01(maxHealthPenalty)));
            _current.Value = Mathf.Max(1f, _max.Value * Mathf.Clamp01(healthFraction));
            RevivedClientRpc();
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void HitClientRpc(DamageInfo info) => Damaged?.Invoke(this, info);

        [Rpc(SendTo.ClientsAndHost)]
        private void HealedClientRpc(float amount) => Healed?.Invoke(this, amount);

        [Rpc(SendTo.ClientsAndHost)]
        private void RevivedClientRpc() => Revived?.Invoke(this);

        private void OnCurrentChanged(float previous, float value)
        {
            Changed?.Invoke(value, _max.Value);
            if (previous > 0f && value <= 0f) Died?.Invoke(this);
        }

        private void OnMaxChanged(float previous, float value) => Changed?.Invoke(_current.Value, value);
    }
}
