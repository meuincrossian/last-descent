using System;
using LastDescent.Core;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>
    /// Thrown items on the number bar (simple controls: pick a slot with a number key, use it with Space / left click):
    /// <list type="bullet">
    /// <item>Attacker key 3: bomb. Limited count (synced). F still throws one directly.</item>
    /// <item>Defender key 3: sticky bomb (sits for a fuse, then explodes). Key 4: slow net (no damage, slows
    /// everything caught, the boss included). Both are paid with the Defender's mana (<see cref="WeaponHolder"/> energy)
    /// and have a cooldown.</item>
    /// </list>
    /// After a throw the player goes back to the weapon in hand. The server validates and spawns the authoritative
    /// bomb; other machines spawn a cosmetic twin.
    /// </summary>
    public class GrenadeThrower : PlayerAbility, IAttackBlocker
    {
        /// <summary>What is selected on the bar.</summary>
        public enum Throwable : byte { None = 0, Bomb = 1, StickyBomb = 2, SlowNet = 3 }

        [SerializeField] private GrenadeDefinition _grenade;
        [SerializeField, Min(0)] private int _startCount;
        [SerializeField, Min(1)] private int _maxCount = 5;
        [Tooltip("Grenades added when this player becomes the Attacker.")]
        [SerializeField, Min(0)] private int _attackerBonus = 3;
        [SerializeField, Min(0.1f)] private float _cooldown = 0.6f;

        [Header("Defender sticky bomb (key 3)")]
        [SerializeField, Min(0)] private int _stickyManaCost = 30;
        [SerializeField, Min(0f)] private float _stickyDamage = 60f;
        [SerializeField, Min(0.1f)] private float _stickyRadius = 2f;
        [SerializeField, Min(0f)] private float _stickyFuse = 1.5f;
        [SerializeField, Min(0f)] private float _stickyCooldown = 2f;

        [Header("Defender slow net (key 4)")]
        [SerializeField, Min(0)] private int _netManaCost = 35;
        [SerializeField, Min(0.1f)] private float _netRadius = 2.5f;
        [Tooltip("Speed multiplier while caught (0.6 = 40% slower).")]
        [SerializeField, Range(0.05f, 1f)] private float _netSlow = 0.6f;
        [SerializeField, Min(0f)] private float _netSlowSeconds = 3f;
        [SerializeField, Min(0f)] private float _netCooldown = 10f;

        private readonly NetworkVariable<int> _count = new();
        private AutoAim _aim;
        private WeaponHolder _weapons;
        private GrenadeDefinition _sticky, _net;
        private float _nextLocal, _nextServer;
        private readonly float[] _readyLocal = new float[4], _readyServer = new float[4];
        private Throwable _selected;

        /// <summary>Grenades left.</summary>
        public int Count => _count.Value;
        /// <summary>Max grenades carried.</summary>
        public int MaxCount => _maxCount;
        /// <summary>Owner: what is selected on the bar (None = the weapon).</summary>
        public Throwable Selected => _selected;
        /// <inheritdoc/>
        public bool BlocksAttack => _selected != Throwable.None;
        /// <summary>Mana price of a Defender gadget (0 for the bomb).</summary>
        public int ManaCost(Throwable t) => t == Throwable.StickyBomb ? _stickyManaCost : t == Throwable.SlowNet ? _netManaCost : 0;
        /// <summary>Owner: seconds until <paramref name="t"/> can be thrown again.</summary>
        public float CooldownRemaining(Throwable t) => Mathf.Max(0f, _readyLocal[(int)t] - Time.time);
        /// <summary>Full cooldown of <paramref name="t"/>.</summary>
        public float CooldownDuration(Throwable t) => t == Throwable.StickyBomb ? _stickyCooldown : t == Throwable.SlowNet ? _netCooldown : _cooldown;

        /// <summary>Raised on every machine. Args: count, max.</summary>
        public event Action<int, int> CountChanged;
        /// <summary>Owner: the selection on the bar changed.</summary>
        public event Action<Throwable> SelectionChanged;

        /// <inheritdoc/>
        protected override void Awake()
        {
            base.Awake();
            _aim = GetComponent<AutoAim>();
            _weapons = GetComponent<WeaponHolder>();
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
        protected override void Bind(IPlayerIntent intent)
        {
            intent.GrenadePressed += OnGrenadePressed;
            intent.SlotSelected += OnSlotSelected;
            intent.PrimaryPressed += OnPrimary;
        }

        /// <inheritdoc/>
        protected override void Unbind(IPlayerIntent intent)
        {
            intent.GrenadePressed -= OnGrenadePressed;
            intent.SlotSelected -= OnSlotSelected;
            intent.PrimaryPressed -= OnPrimary;
        }

        /// <summary>Server: add grenades (clamped). Returns false if already full.</summary>
        public bool ServerAdd(int amount, GrenadeDefinition type = null)
        {
            if (!IsServer || _count.Value >= _maxCount) return false;
            if (type) _grenade = type;
            _count.Value = Mathf.Clamp(_count.Value + amount, 0, _maxCount);
            return true;
        }

        /// <summary>
        /// Which throwable a number key picks for <paramref name="role"/>: Attacker 3 = bomb; Defender 3 = sticky bomb,
        /// 4 = slow net; anything else = none (the weapon or a trap).
        /// </summary>
        public static Throwable ForKey(PlayerRole role, int key) => role switch
        {
            PlayerRole.Attacker when key == 3 => Throwable.Bomb,
            PlayerRole.Defender when key == 3 => Throwable.StickyBomb,
            PlayerRole.Defender when key == 4 => Throwable.SlowNet,
            _ => Throwable.None,
        };

        private void OnSlotSelected(int key)
        {
            var pick = ForKey(Avatar.Role, key);
            if (pick == Throwable.Bomb && _count.Value <= 0) { GameEvents.RaiseNotify("NO BOMBS", 1.2f); pick = Throwable.None; }
            Select(pick);
        }

        private void Select(Throwable t)
        {
            if (_selected == t) return;
            _selected = t;
            SelectionChanged?.Invoke(t);
        }

        private void OnPrimary()
        {
            if (_selected == Throwable.None || !Avatar.CanAct) return;
            var t = _selected;
            if (Time.time < _readyLocal[(int)t]) return;
            if (t == Throwable.Bomb && (_count.Value <= 0 || Time.time < _nextLocal)) return;
            int cost = ManaCost(t);
            if (cost > 0 && _weapons && _weapons.Energy < cost) { GameEvents.RaiseNotify("NOT ENOUGH MANA", 1.2f); return; }
            if (t == Throwable.Bomb) _nextLocal = Time.time + _cooldown;
            else _readyLocal[(int)t] = Time.time + CooldownDuration(t);
            ThrowRpc((byte)t, AimPoint(Definition(t)));
            Select(Throwable.None); // back to the weapon in hand
        }

        // F: the Attacker's direct bomb throw (still works next to the number bar).
        private void OnGrenadePressed()
        {
            if (!_grenade || !Avatar.CanAct || _count.Value <= 0 || Time.time < _nextLocal) return;
            _nextLocal = Time.time + _cooldown;
            ThrowRpc((byte)Throwable.Bomb, AimPoint(_grenade));
        }

        private Vector2 AimPoint(GrenadeDefinition def)
        {
            Vector2 from = transform.position;
            float distance = def ? def.ThrowDistance : 6f;
            return _aim && _aim.Target
                ? (Vector2)_aim.Target.position
                : from + (_aim ? _aim.Direction : Vector2.down) * distance;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ThrowRpc(byte kind, Vector2 target)
        {
            var t = (Throwable)kind;
            var def = Definition(t);
            if (!def || !Avatar.CanAct) return;
            if (t == Throwable.Bomb)
            {
                if (_count.Value <= 0 || Time.time < _nextServer) return;
                _nextServer = Time.time + _cooldown * 0.8f;
                _count.Value--;
            }
            else
            {
                if (Avatar.Role != PlayerRole.Defender || Time.time < _readyServer[kind]) return;
                if (_weapons && !_weapons.ServerSpendEnergy(ManaCost(t))) return;
                _readyServer[kind] = Time.time + CooldownDuration(t) * 0.8f;
            }
            Vector2 from = transform.position;
            target = from + Vector2.ClampMagnitude(target - from, def.ThrowDistance);
            Spawn(def, from, target, true);
            ThrowFeedbackRpc(kind, from, target);
        }

        [Rpc(SendTo.NotServer)]
        private void ThrowFeedbackRpc(byte kind, Vector2 from, Vector2 target) => Spawn(Definition((Throwable)kind), from, target, false);

        private GrenadeDefinition Definition(Throwable t)
        {
            if (!_grenade) return null;
            switch (t)
            {
                case Throwable.StickyBomb:
                    if (!_sticky) _sticky = _grenade.Variant("Sticky bomb", _stickyDamage, _stickyRadius, _stickyFuse, 1f, 0f);
                    return _sticky;
                case Throwable.SlowNet:
                    if (!_net) _net = _grenade.Variant("Slow net", 0f, _netRadius, 0f, _netSlow, _netSlowSeconds);
                    return _net;
                default: return _grenade;
            }
        }

        private void Spawn(GrenadeDefinition def, Vector2 from, Vector2 target, bool authoritative)
        {
            if (!def || !def.Prefab) return;
            var g = PoolRegistry.Get(def.Prefab, from, Quaternion.identity);
            if (g) g.Throw(def, target, authoritative, Avatar.Health.Team, OwnerClientId);
        }

        private void OnRoleChanged(PlayerRole role)
        {
            Select(Throwable.None);
            if (IsServer && role == PlayerRole.Attacker && _attackerBonus > 0) ServerAdd(_attackerBonus);
        }

        private void OnCountChanged(int previous, int value)
        {
            if (value <= 0 && _selected == Throwable.Bomb) Select(Throwable.None);
            CountChanged?.Invoke(value, _maxCount);
        }

        /// <inheritdoc/>
        public override void OnDestroy()
        {
            if (_sticky) Destroy(_sticky);
            if (_net) Destroy(_net);
            base.OnDestroy();
        }
    }
}
