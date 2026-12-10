using System;
using LastDescent.Core;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace LastDescent.Enemies
{
    /// <summary>
    /// One enemy. AI runs on the server only (<see cref="EnemyStateMachine"/>); clients see it through
    /// NetworkTransform (server authority), NetworkRigidbody2D and NetworkAnimator.
    /// Body: Dynamic Rigidbody2D (gravity 0, rotation frozen) steered by <see cref="EnemyMotor"/> over a
    /// NavMeshPlus surface; collider on layer Enemy. HP from <see cref="Health"/> (Team.Enemy).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Health), typeof(StatusEffects))]
    public class Enemy : NetworkBehaviour, IEnemyContext, LastDescent.FX.IDeathFxSource
    {
        [SerializeField] private EnemyDefinition _definition;
        [SerializeField] private Animator _animator;
        [Tooltip("Tinted during the attack windup (telegraph).")]
        [SerializeField] private SpriteRenderer _sprite;
        [SerializeField] private Color _windupTint = new(1f, 0.45f, 0.45f, 1f);
        [Tooltip("Log every FSM transition (debug).")]
        [SerializeField] private bool _logTransitions;

        private static readonly Collider2D[] Hits = new Collider2D[16];

        private readonly NetworkVariable<bool> _telegraphing = new();

        private Health _health;
        private StatusEffects _status;
        private Rigidbody2D _body;
        private NavMeshAgent _agent;
        private Collider2D[] _colliders;
        private EnemyMotor _motor;
        private EnemyAnimationDriver _anim;
        private EnemyStateMachine _machine;
        private System.Random _rng;

        private IDamageable _target;
        private Transform _goal;
        private IDamageable _goalDamageable;
        private SpawnerMode _mode = SpawnerMode.RoomEncounter;
        private int _seed;
        private Vector2 _facing = Vector2.down;
        private float _cooldownUntil;
        private float _nextContactTime;
        private DamageInfo _lastHit;
        private bool _silentDeath;
        private Func<DamageInfo, bool> _recordHit;

        /// <summary>Server: raised once when this enemy dies.</summary>
        public event Action<Enemy> ServerDied;
        /// <summary>Server: any enemy died. Args: enemy, killer avatar (null if not killed by a player).</summary>
        public static event Action<Enemy, IPlayerAvatar> AnyKilled;

        /// <summary>Data.</summary>
        public EnemyDefinition Definition => _definition;
        /// <summary>HP component.</summary>
        public Health Health => _health;
        /// <summary>Spawn mode this enemy was created for.</summary>
        public SpawnerMode Mode => _mode;
        /// <summary>Current AI state (server; null on clients).</summary>
        public EnemyState CurrentState => _machine?.Current;

        private void Awake()
        {
            _health = GetComponent<Health>();
            _status = GetComponent<StatusEffects>();
            _body = GetComponent<Rigidbody2D>();
            _agent = GetComponent<NavMeshAgent>();
            _colliders = GetComponentsInChildren<Collider2D>();
            if (!_animator) _animator = GetComponentInChildren<Animator>();
            if (!_sprite) _sprite = GetComponentInChildren<SpriteRenderer>();
            if (_agent)
            {
                _agent.updatePosition = false;
                _agent.updateRotation = false;
                _agent.updateUpAxis = false;
            }
        }

        /// <summary>Server, before Spawn(): who spawned it and where corridor enemies walk.</summary>
        public void Configure(SpawnerMode mode, Transform goal, int seed)
        {
            _mode = mode;
            _goal = goal;
            _goalDamageable = goal ? goal.GetComponentInParent<IDamageable>() : null;
            _seed = seed;
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            _telegraphing.OnValueChanged += OnTelegraphChanged;
            _health.Died += OnHealthDied;
            if (!IsServer)
            {
                if (_agent) _agent.enabled = false;
                return;
            }

            _rng = new System.Random(_seed != 0 ? _seed : Environment.TickCount ^ (int)NetworkObjectId);
            if (_definition) _health.SetMax(_definition.MaxHealth);
            _recordHit ??= RecordHit;
            _health.CanBeDamaged = _recordHit;
            _health.Damaged += OnDamaged;
            _motor = new EnemyMotor(_body, _agent) { Acceleration = _definition ? _definition.Acceleration : 25f };
            _motor.Warp(_body.position);
            _anim = new EnemyAnimationDriver(_animator);
            _machine = new EnemyStateMachine(this);
            if (_logTransitions) _machine.Changed += (a, b) => Debug.Log($"[LD] {name}: {a?.GetType().Name} -> {b.GetType().Name}", this);
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            _telegraphing.OnValueChanged -= OnTelegraphChanged;
            _health.Died -= OnHealthDied;
            _health.Damaged -= OnDamaged;
            if (_recordHit != null && _health.CanBeDamaged == _recordHit) _health.CanBeDamaged = null;
        }

        private void FixedUpdate()
        {
            if (!IsServer || !IsSpawned || _machine == null || !_definition) return;
            float dt = Time.fixedDeltaTime;
            _machine.Tick(dt);
            _motor.FixedTick(dt, _status.SpeedMultiplier);
            UpdateAnimation();
        }

        private void UpdateAnimation()
        {
            switch (_machine.Current)
            {
                case AttackState: return; // started in BeginWindup
                case StunnedState: _anim.Play(EnemyAnim.Hit, _facing); return;
                case DeadState: _anim.Play(EnemyAnim.Death, _facing); return;
            }
            Vector2 v = _motor.Velocity;
            if (v.sqrMagnitude > 0.04f) { _facing = v; _anim.Play(EnemyAnim.Move, _facing); }
            else _anim.Play(EnemyAnim.Idle, _facing);
        }

        // ---------- IEnemyContext ----------

        /// <inheritdoc/>
        public bool IsAlive => _health && _health.IsAlive;
        /// <inheritdoc/>
        public bool IsStunned => _status && _status.IsStunned;
        /// <inheritdoc/>
        public bool HasTarget => IsValid(_target);
        /// <inheritdoc/>
        public bool HasGoal => _goal;
        /// <inheritdoc/>
        public bool AttackReady => Time.time >= _cooldownUntil;
        /// <inheritdoc/>
        public float Windup => _definition.Windup;
        /// <inheritdoc/>
        public float Recover => _definition.Recover;
        /// <inheritdoc/>
        public float DeathDuration => _definition.DeathDuration;

        /// <inheritdoc/>
        public bool TargetInAttackRange
        {
            get
            {
                if (!HasTarget) return false;
                Vector2 to = TargetPosition - _body.position;
                if (to.magnitude > _definition.AttackRange) return false;
                if (_definition.AttackType != EnemyAttackType.Ranged) return true;
                var block = Physics2D.Raycast(_body.position, to.normalized, to.magnitude, Layers.ProjectileBlockers);
                return !block.collider;
            }
        }

        private Vector2 TargetPosition => _target != null ? (Vector2)_target.transform.position : _body.position;

        /// <inheritdoc/>
        public bool RefreshTarget()
        {
            float radius = _mode == SpawnerMode.CorridorPressure
                ? Mathf.Min(_definition.AggroRadius, _definition.CorridorAggroRadius)
                : _definition.AggroRadius;
            Vector2 pos = _body.position;

            // Keep the current target while it stays a little beyond the radius (hysteresis).
            if (IsValid(_target) && ((Vector2)_target.transform.position - pos).sqrMagnitude <= radius * radius * 1.69f)
            {
                var closer = FindNearest(pos, radius);
                if (closer != null) _target = closer;
                return true;
            }

            _target = FindNearest(pos, radius);
            // The corridor goal (seal core) is attacked once reached even if its collider is not on layer Player.
            if (_target == null && IsValid(_goalDamageable) && ((Vector2)_goal.position - pos).sqrMagnitude <= radius * radius)
                _target = _goalDamageable;
            return HasTarget;
        }

        private IDamageable FindNearest(Vector2 pos, float radius)
        {
            var filter = new ContactFilter2D { useTriggers = true, useLayerMask = true, layerMask = Layers.Players };
            int n = Physics2D.OverlapCircle(pos, radius, filter, Hits);
            IDamageable best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var d = Hits[i].GetComponentInParent<IDamageable>();
                if (!IsValid(d)) continue;
                float dist = ((Vector2)d.transform.position - pos).sqrMagnitude;
                if (dist < bestD) { bestD = dist; best = d; }
            }
            return best;
        }

        private static bool IsValid(IDamageable d) =>
            d != null && (d as UnityEngine.Object) != null && d.Team == Team.Player && d.IsAlive;

        /// <inheritdoc/>
        public void MoveToTarget() => _motor.MoveTo(TargetPosition, _definition.MoveSpeed);
        /// <inheritdoc/>
        public void MoveToGoal() { if (_goal) _motor.MoveTo(_goal.position, _definition.MoveSpeed); }
        /// <inheritdoc/>
        public void StopMoving() => _motor.Stop();

        /// <inheritdoc/>
        public void FaceTarget()
        {
            if (!HasTarget) return;
            Vector2 to = TargetPosition - _body.position;
            if (to.sqrMagnitude > 0.0001f) _facing = to;
        }

        /// <inheritdoc/>
        public void BeginWindup()
        {
            _anim.Play(EnemyAnim.Attack, _facing, restart: true);
            _telegraphing.Value = true;
        }

        /// <inheritdoc/>
        public void Strike()
        {
            _cooldownUntil = Time.time + _definition.Cooldown;
            if (_status.IsStunned) return;
            if (_definition.AttackType == EnemyAttackType.Ranged) FireProjectiles();
            else MeleeHit();
        }

        /// <inheritdoc/>
        public string DeathFxId => _definition ? _definition.DeathFx : null;

        // Every machine: the attack's pixelfx where the swing lands (cosmetic).
        [Rpc(SendTo.ClientsAndHost)]
        private void StrikeFxRpc(Vector2 center, Vector2 direction)
        {
            if (_definition && !string.IsNullOrEmpty(_definition.AttackFx))
                LastDescent.FX.FXEvents.PixelFx(_definition.AttackFx, center, direction, 0.6f);
        }

        /// <inheritdoc/>
        public void EndAttack()
        {
            if (IsSpawned) _telegraphing.Value = false;
        }

        /// <inheritdoc/>
        public void Stagger()
        {
            _motor.Release();
            _anim.Play(EnemyAnim.Hit, _facing, restart: true);
        }

        /// <inheritdoc/>
        public void OnDied()
        {
            _motor.Release();
            _body.linearVelocity = Vector2.zero;
            if (_agent) _agent.enabled = false;
            _anim.Play(EnemyAnim.Death, _facing, restart: true);
            if (!_silentDeath)
            {
                var killer = EnemyRewards.Grant(_definition, _lastHit, _mode == SpawnerMode.CorridorPressure, _body.position);
                EnemyRewards.SpawnLoot(LootTable.Roll(_definition.DropTable, _rng), _body.position, _rng);
                AnyKilled?.Invoke(this, killer);
            }
            ServerDied?.Invoke(this);
        }

        /// <inheritdoc/>
        public void Despawn()
        {
            if (IsSpawned) NetworkObject.Despawn(true);
            else Destroy(gameObject);
        }

        // ---------- Server API ----------

        /// <summary>Server: kill without rewards or loot (pillar stopped, room reset).</summary>
        public void ServerKillSilently()
        {
            if (!IsServer || !IsAlive) return;
            _silentDeath = true;
            _health.Kill();
        }

        // ---------- Combat ----------

        private void MeleeHit()
        {
            Vector2 pos = _body.position;
            Vector2 dir = _facing.sqrMagnitude > 0f ? _facing.normalized : Vector2.down;
            if (_definition.LungeImpulse > 0f)
            {
                _motor.Release();
                _body.AddForce(dir * _definition.LungeImpulse, ForceMode2D.Impulse);
            }

            Vector2 center = pos + dir * (_definition.AttackRange * 0.5f);
            if (!string.IsNullOrEmpty(_definition.AttackFx)) StrikeFxRpc(center, dir);
            var filter = new ContactFilter2D { useTriggers = true, useLayerMask = true, layerMask = Layers.Players };
            int n = Physics2D.OverlapCircle(center, _definition.MeleeHitRadius, filter, Hits);
            for (int i = 0; i < n; i++)
            {
                var d = Hits[i].GetComponentInParent<IDamageable>();
                if (!IsValid(d) || AlreadyHit(d, i)) continue;
                d.ApplyDamage(new DamageInfo(_definition.AttackDamage, (Vector2)d.transform.position - pos, Team.Enemy, _definition.AttackKnockback));
            }
            // The corridor goal may sit on another layer: hit it directly when in reach.
            if (_target == _goalDamageable && IsValid(_goalDamageable) &&
                ((Vector2)_goal.position - pos).magnitude <= _definition.AttackRange + _definition.MeleeHitRadius &&
                !HitListContains(_goalDamageable, n))
                _goalDamageable.ApplyDamage(new DamageInfo(_definition.AttackDamage, dir, Team.Enemy));
        }

        private static bool AlreadyHit(IDamageable d, int upTo)
        {
            for (int j = 0; j < upTo; j++)
                if (Hits[j] && Hits[j].GetComponentInParent<IDamageable>() == d) return true;
            return false;
        }

        private static bool HitListContains(IDamageable d, int count) => AlreadyHit(d, count);

        private void FireProjectiles()
        {
            var p = _definition.Projectile;
            if (p == null || !p.Prefab) return;
            Vector2 origin = _body.position + p.MuzzleOffset;
            Vector2 aim = HasTarget ? TargetPosition + new Vector2(0f, 0.3f) - origin : _facing;
            for (int i = 0; i < p.Count; i++)
            {
                float t = p.Count == 1 ? 0f : i / (float)(p.Count - 1) - 0.5f;
                Vector2 dir = Quaternion.Euler(0f, 0f, t * p.SpreadDegrees) * aim.normalized;
                SpawnProjectile(origin, dir, authoritative: true);
                FireCosmeticRpc(origin, dir);
            }
        }

        private void SpawnProjectile(Vector2 origin, Vector2 dir, bool authoritative)
        {
            var p = _definition.Projectile;
            var proj = PoolRegistry.Get(p.Prefab, origin, Quaternion.identity);
            if (proj) proj.Launch(dir, p.Speed, _definition.AttackDamage, _definition.AttackKnockback, p.Lifetime, authoritative);
        }

        [Rpc(SendTo.NotServer)]
        private void FireCosmeticRpc(Vector2 origin, Vector2 dir) => SpawnProjectile(origin, dir, authoritative: false);

        private void OnCollisionStay2D(Collision2D collision)
        {
            if (!IsServer || !IsSpawned || !_definition || _definition.ContactDamage <= 0f || !IsAlive) return;
            if (Time.time < _nextContactTime) return;
            var d = collision.collider.GetComponentInParent<IDamageable>();
            if (!IsValid(d)) return;
            _nextContactTime = Time.time + _definition.ContactInterval;
            Vector2 dir = (Vector2)d.transform.position - _body.position;
            d.ApplyDamage(new DamageInfo(_definition.ContactDamage, dir, Team.Enemy, _definition.AttackKnockback * 0.5f));
        }

        // ---------- Health hooks ----------

        // Runs before Health applies the hit, so the killing blow is recorded before Died fires.
        private bool RecordHit(DamageInfo info)
        {
            _lastHit = info;
            return true;
        }

        private void OnDamaged(Health h, DamageInfo info)
        {
            if (!IsServer || !IsAlive || _machine == null) return;
            float effective = info.Knockback * (1f - _definition.KnockbackResistance);
            if (effective >= _definition.StunKnockbackThreshold && _definition.StunKnockbackThreshold > 0f)
                _machine.Stun(_definition.StunDuration);
        }

        private void OnHealthDied(Health h)
        {
            // Every machine: corpses must not block the (owner-moved) players.
            foreach (var c in _colliders) if (c) c.enabled = false;
            if (_sprite) _sprite.color = Color.white;
        }

        private void OnTelegraphChanged(bool previous, bool value)
        {
            if (_sprite) _sprite.color = value ? _windupTint : Color.white;
        }

        private void OnDrawGizmosSelected()
        {
            if (!_definition) return;
            Gizmos.color = new Color(1f, 0.8f, 0f, 0.4f);
            Gizmos.DrawWireSphere(transform.position, _definition.AggroRadius);
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, _definition.AttackRange);
            if (_target != null && (_target as UnityEngine.Object) != null) Gizmos.DrawLine(transform.position, _target.transform.position);
        }
    }
}
