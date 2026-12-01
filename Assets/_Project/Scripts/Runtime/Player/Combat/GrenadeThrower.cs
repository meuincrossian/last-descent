using System;
using LastDescent.Core;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>
    /// R throws a grenade toward the auto-aim target (or the aim direction). Limited count, synced.
    /// Server spawns the authoritative grenade; other machines spawn a cosmetic twin.
    /// </summary>
    public class GrenadeThrower : PlayerAbility
    {
        [SerializeField] private GrenadeDefinition _grenade;
        [SerializeField, Min(0)] private int _startCount;
        [SerializeField, Min(1)] private int _maxCount = 5;
        [Tooltip("Grenades added when this player becomes the Attacker.")]
        [SerializeField, Min(0)] private int _attackerBonus = 3;
        [SerializeField, Min(0.1f)] private float _cooldown = 0.6f;

        private readonly NetworkVariable<int> _count = new();
        private AutoAim _aim;
        private float _nextLocal, _nextServer;

        /// <summary>Grenades left.</summary>
        public int Count => _count.Value;
        /// <summary>Max grenades carried.</summary>
        public int MaxCount => _maxCount;
        /// <summary>Raised on every machine. Args: count, max.</summary>
        public event Action<int, int> CountChanged;

        /// <inheritdoc/>
        protected override void Awake()
        {
            base.Awake();
            _aim = GetComponent<AutoAim>();
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            _count.OnValueChanged += OnCountChanged;
            Avatar.RoleChanged += OnRoleChanged;
            if (IsServer) _count.Value = Mathf.Min(_startCount, _maxCount);
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();
            _count.OnValueChanged -= OnCountChanged;
            Avatar.RoleChanged -= OnRoleChanged;
        }

        /// <inheritdoc/>
        protected override void Bind(IPlayerIntent intent) => intent.GrenadePressed += OnGrenadePressed;
        /// <inheritdoc/>
        protected override void Unbind(IPlayerIntent intent) => intent.GrenadePressed -= OnGrenadePressed;

        /// <summary>Server: add grenades (clamped). Returns false if already full.</summary>
        public bool ServerAdd(int amount, GrenadeDefinition type = null)
        {
            if (!IsServer || _count.Value >= _maxCount) return false;
            if (type) _grenade = type;
            _count.Value = Mathf.Clamp(_count.Value + amount, 0, _maxCount);
            return true;
        }

        private void OnGrenadePressed()
        {
            if (!_grenade || !Avatar.CanAct || _count.Value <= 0 || Time.time < _nextLocal) return;
            _nextLocal = Time.time + _cooldown;
            Vector2 from = transform.position;
            Vector2 target = _aim && _aim.Target
                ? (Vector2)_aim.Target.position
                : from + (_aim ? _aim.Direction : Vector2.down) * _grenade.ThrowDistance;
            ThrowRpc(target);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ThrowRpc(Vector2 target)
        {
            if (!Avatar.CanAct || _count.Value <= 0 || Time.time < _nextServer) return;
            _nextServer = Time.time + _cooldown * 0.8f;
            _count.Value--;
            Vector2 from = transform.position;
            target = from + Vector2.ClampMagnitude(target - from, _grenade.ThrowDistance);
            Spawn(from, target, true);
            ThrowFeedbackRpc(from, target);
        }

        [Rpc(SendTo.NotServer)]
        private void ThrowFeedbackRpc(Vector2 from, Vector2 target) => Spawn(from, target, false);

        private void Spawn(Vector2 from, Vector2 target, bool authoritative)
        {
            if (!_grenade || !_grenade.Prefab) return;
            var g = PoolRegistry.Get(_grenade.Prefab, from, Quaternion.identity);
            if (g) g.Throw(_grenade, target, authoritative, Avatar.Health.Team, OwnerClientId);
        }

        private void OnRoleChanged(PlayerRole role)
        {
            if (IsServer && role == PlayerRole.Attacker && _attackerBonus > 0) ServerAdd(_attackerBonus);
        }

        private void OnCountChanged(int previous, int value) => CountChanged?.Invoke(value, _maxCount);
    }
}
