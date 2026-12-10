using System;
using System.Collections;
using System.Collections.Generic;
using LastDescent.Core;
using LastDescent.FX;
using Unity.Netcode;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace LastDescent.Boss
{
    /// <summary>
    /// The Guardian boss (server-authoritative). Waits in Room 6 until <see cref="BossEncounter.Request"/>, then plays
    /// the intro, walks toward the nearest player and runs the attack loop (<see cref="AttackCycle"/> +
    /// <see cref="AttackSelector"/>). Damage hits the pylon armor pool first (<see cref="BossArmorPool"/>), then HP.
    /// The fight clock (<see cref="BossTimeline"/>) starts pylon spawns at 10 s and escalates at 30 s.
    /// </summary>
    [RequireComponent(typeof(Health), typeof(Rigidbody2D))]
    public class Guardian : NetworkBehaviour, IBossAttackHost, IAimPriority
    {
        [SerializeField] private BossDefinition _definition;
        [Tooltip("The four pylons, in slot order. Set by BossSceneWiring.")]
        [SerializeField] private ArmorPylon[] _pylons = Array.Empty<ArmorPylon>();
        [SerializeField] private BossProjectile _projectilePrefab;
        [SerializeField] private GuardianVisual _visual;
        [SerializeField] private ArmorShieldVisual _shield;
        [SerializeField] private BossFx _fx;
        [SerializeField, Min(0.1f)] private float _bodyRadius = 1.2f;
        [SerializeField] private int _randomSeed;

        private readonly NetworkVariable<bool> _engaged = new();
        private readonly NetworkVariable<byte> _phase = new(1);
        private readonly NetworkVariable<float> _armorFraction = new();
        private readonly NetworkVariable<byte> _activePylons = new();

        private readonly AttackCycle _cycle = new();
        private readonly BossAttackRun _run = new();
        private readonly Dictionary<Object, float> _contactReadyAt = new();
        private readonly HashSet<Object> _scratchHits = new();
        private readonly List<IAttackOption> _options = new();

        private Health _health;
        private Rigidbody2D _body;
        private Collider2D[] _colliders;
        private BossArmorPool _armor;
        private BossTimeline _timeline;
        private AttackSelector _selector;
        private Random _rng;
        private BossAttack _current;
        private float _introEndsAt;
        private bool _fighting;
        private bool _dead;
        private bool _enraged;
        private float _nextArmorFxAt;
        private float _windupEndsAt;

        /// <summary>Every machine: armor changed. Args: fraction 0..1, active pylons.</summary>
        public event Action<float, int> ArmorChanged;

        /// <summary>Boss HP component.</summary>
        public Health Health => _health;
        /// <summary>Tunables.</summary>
        public BossDefinition Definition => _definition;
        /// <summary>True once the fight was requested.</summary>
        public bool IsEngaged => _engaged.Value;
        /// <inheritdoc/>
        public int AimPriority => _engaged.Value ? 1 : 0;
        /// <summary>Armor fraction (synced).</summary>
        public float ArmorFraction => _armorFraction.Value;
        /// <summary>Current attack state (server).</summary>
        public AttackState AttackState => _cycle.State;
        /// <summary>
        /// Every machine: true while the boss winds up an attack (set by the windup RPC, so host and client agree).
        /// Ends when the strike starts or the boss dies. The HUD shows the kit's "BOSS INCOMING" alert from it.
        /// </summary>
        public bool IsWindingUp => !_dead && Time.time < _windupEndsAt;

        // ---------------- IBossAttackHost ----------------

        /// <inheritdoc/>
        public Vector2 Position => _body ? _body.position : (Vector2)transform.position;
        /// <inheritdoc/>
        public Vector2 TargetPosition
        {
            get
            {
                var p = PlayerRegistry.NearestAlive(Position);
                return p != null ? (Vector2)p.gameObject.transform.position : Position + Vector2.down;
            }
        }
        /// <inheritdoc/>
        public int Phase => _phase.Value;
        /// <inheritdoc/>
        public int ExtraProjectiles => Phase >= 2 && _definition ? _definition.Phase2ExtraProjectiles : 0;
        /// <inheritdoc/>
        public int ActivePylonCount => _armor?.ActiveCount ?? 0;
        /// <inheritdoc/>
        public float BodyRadius => _bodyRadius;

        private float Tempo => (Phase >= 2 ? _definition.Phase2Tempo : 1f) * (_enraged ? _definition.EnrageTempo : 1f);
        private float SpeedMultiplier => (Phase >= 2 ? _definition.Phase2MoveSpeedMultiplier : 1f) * (_enraged ? _definition.EnrageMoveSpeedMultiplier : 1f)
            * (_status ? _status.SpeedMultiplier : 1f); // the Defender's slow net
        private StatusEffects _status;

        private void Awake()
        {
            _health = GetComponent<Health>();
            _body = GetComponent<Rigidbody2D>();
            _status = GetComponent<StatusEffects>();
            if (!_status) _status = gameObject.AddComponent<StatusEffects>();
            _colliders = GetComponents<Collider2D>();
            _armor = new BossArmorPool(Mathf.Max(1, _pylons.Length));
            _cycle.StateChanged += OnAttackStateChanged;
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            _health.Damaged += OnDamaged;
            _health.Died += OnDied;
            _phase.OnValueChanged += OnPhaseChanged;
            _armorFraction.OnValueChanged += OnArmorValueChanged;
            _activePylons.OnValueChanged += OnPylonCountChanged;
            if (_shield) _shield.Set(_armorFraction.Value);

            if (!IsServer) return;
            if (!_definition) { Debug.LogError("[LD] Guardian has no BossDefinition.", this); return; }
            _health.SetMax(_definition.MaxHealth);
            _health.CanBeDamaged = _ => _engaged.Value && !_dead;
            _health.ModifyIncoming = AbsorbWithArmor;
            _health.Changed += OnHealthChangedServer;
            _rng = _randomSeed != 0 ? new Random(_randomSeed) : new Random();
            _options.Clear();
            foreach (var a in _definition.Attacks) _options.Add(a);
            _selector = new AttackSelector(_options);
            _timeline = new BossTimeline(_definition.FirstSpawnsTime, _definition.EscalationTime, _definition.EnrageTime);
            foreach (var p in _pylons) if (p) p.Destroyed += OnPylonDestroyed;
            BossEncounter.Requested += ServerStartFight;
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            // The fight ends with the Guardian: leaving mid-fight (or a test teardown) must not leave the static
            // flag set, or the next run treats the idle Guardian as fighting (DebugCheats.KillAllEnemies kills it).
            BossEncounter.IsActive = false;
            _health.Damaged -= OnDamaged;
            _health.Died -= OnDied;
            _phase.OnValueChanged -= OnPhaseChanged;
            _armorFraction.OnValueChanged -= OnArmorValueChanged;
            _activePylons.OnValueChanged -= OnPylonCountChanged;
            if (!IsServer) return;
            _health.Changed -= OnHealthChangedServer;
            foreach (var p in _pylons) if (p) p.Destroyed -= OnPylonDestroyed;
            BossEncounter.Requested -= ServerStartFight;
        }

        /// <summary>Editor/debug: start the fight as if Flow requested it.</summary>
        [ContextMenu("Debug: Request fight")]
        private void DebugRequest() => BossEncounter.Request();

        // ---------------- Fight start ----------------

        private void ServerStartFight()
        {
            if (!IsServer || _engaged.Value || _dead || !_definition) return;
            _engaged.Value = true;
            BossEncounter.IsActive = true;
            for (int i = 0; i < _pylons.Length; i++)
                if (_pylons[i]) _pylons[i].ServerActivate(i, _definition.PylonMaxHealth, transform);
            _armor.Activate(_definition.ArmorPerPylon);
            for (int i = 0; i < _pylons.Length; i++) if (!_pylons[i]) _armor.Remove(i);
            PushArmor();
            _introEndsAt = Time.time + _definition.IntroDuration;
            IntroClientRpc(Position, _definition.IntroDuration);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void IntroClientRpc(Vector2 position, float seconds)
        {
            BossEncounter.RaiseIntroStarted(position, seconds);
            FXEvents.PixelFxRadius(PixelFxId.SummonRise, position, 3f);
            FXEvents.PixelFxRadius(PixelFxId.RuneCircle, position, 4f);
            if (_fx) _fx.Roar(position, 0.8f);
            else GameEvents.RaiseShake(position, 0.8f);
            if (_visual) _visual.PlayAttack(Vector2.down);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void StartedClientRpc() => BossEncounter.RaiseStarted();

        // ---------------- Server loop ----------------

        private void Update()
        {
            if (!IsServer || !_engaged.Value || _dead) return;
            if (!_fighting)
            {
                if (Time.time < _introEndsAt) return;
                _fighting = true;
                _cycle.StartIdle(NextIdle());
                StartedClientRpc();
            }

            foreach (var cue in _timeline.Advance(Time.deltaTime)) HandleCue(cue);
            if (_armor.Tick(Time.deltaTime, _definition.ArmorRegenPerPylonPerSecond, _definition.ArmorRegenDelay)) PushArmor();
        }

        private void FixedUpdate()
        {
            if (!IsServer || !IsSpawned) return;
            if (!_fighting || _dead) { _body.linearVelocity = Vector2.zero; return; }

            float dt = Time.fixedDeltaTime;
            _cycle.Tick(dt, NextIdle());
            if (_cycle.State == AttackState.Execute && _current)
            {
                _run.ExecuteElapsed += dt;
                _current.OnTick(this, _run, dt);
            }
            if (_cycle.WantsChoice) ChooseAttack();

            if (_cycle.State == AttackState.Idle) Steer();
            else if (_cycle.State != AttackState.Execute) _body.linearVelocity = Vector2.zero;
        }

        private void Steer()
        {
            var target = PlayerRegistry.NearestAlive(Position);
            if (target == null) { _body.linearVelocity = Vector2.zero; return; }
            Vector2 to = (Vector2)target.gameObject.transform.position - Position;
            _body.linearVelocity = to.magnitude > _definition.PreferredDistance
                ? to.normalized * (_definition.MoveSpeed * SpeedMultiplier)
                : Vector2.zero;
        }

        private float NextIdle()
        {
            var r = _definition.IdleTimeRange;
            double t = _rng != null ? _rng.NextDouble() : 0.5;
            return Mathf.Lerp(r.x, Mathf.Max(r.x, r.y), (float)t) * Tempo;
        }

        private void ChooseAttack()
        {
            float distance = Vector2.Distance(Position, TargetPosition);
            int index = _selector.Pick(Time.time, Phase, distance, _rng, i => _definition.Attacks[i].CanUse(this));
            if (index < 0) { _cycle.StartIdle(0.3f); return; }

            _current = _definition.Attacks[index];
            _selector.MarkUsed(index, Time.time, Tempo);
            _run.Clear();
            _body.linearVelocity = Vector2.zero;
            float windup = _current.Windup * Tempo;
            _current.OnWindup(this, _run, windup);
            WindupClientRpc(windup);
            _cycle.Begin(windup, _current.ExecuteDuration(this, _run), _current.Recover * Tempo);
        }

        private void OnAttackStateChanged(AttackState previous, AttackState next)
        {
            if (!_current) return;
            if (next == AttackState.Execute) _current.OnExecute(this, _run);
            else if (previous == AttackState.Execute) { _current.OnEnd(this, _run); _body.linearVelocity = Vector2.zero; }
            if (next == AttackState.Idle) _current = null;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void WindupClientRpc(float seconds)
        {
            _windupEndsAt = Time.time + seconds;
            if (_visual) _visual.PlayWindup(seconds);
        }

        private void HandleCue(BossCue cue)
        {
            switch (cue)
            {
                case BossCue.FirstSpawns:
                    foreach (var p in _pylons) if (p && p.IsActive) p.ServerBeginSpawning();
                    break;
                case BossCue.Escalation:
                    _armor.RaiseMax(_definition.EscalationArmorPerPylon, refill: false);
                    PushArmor();
                    foreach (var p in _pylons) if (p && p.IsActive) p.ServerEscalate();
                    EscalationClientRpc(Position);
                    break;
                case BossCue.Enrage:
                    _enraged = true;
                    EnragedClientRpc(Position);
                    break;
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void EscalationClientRpc(Vector2 position)
        {
            if (_fx) _fx.Roar(position, 0.5f);
            GameEvents.RaiseNotify("The pylons surge — more minions!", 2.5f);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void EnragedClientRpc(Vector2 position)
        {
            if (_fx) _fx.Roar(position, 0.9f);
            BossEncounter.RaiseEnraged();
            GameEvents.RaiseNotify("The Guardian is enraged!", 2.5f);
        }

        // ---------------- Armor ----------------

        private float AbsorbWithArmor(DamageInfo info)
        {
            float left = _armor.Absorb(info.Amount);
            if (left < info.Amount)
            {
                PushArmor();
                if (Time.time >= _nextArmorFxAt) { _nextArmorFxAt = Time.time + 0.1f; ArmorHitClientRpc(); }
            }
            return left;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ArmorHitClientRpc() { if (_shield) _shield.Hit(); }

        private void OnPylonDestroyed(ArmorPylon pylon)
        {
            int slot = pylon.Slot >= 0 ? pylon.Slot : Array.IndexOf(_pylons, pylon);
            if (_armor.Remove(slot)) PushArmor();
        }

        private void PushArmor()
        {
            _armorFraction.Value = _armor.Fraction;
            _activePylons.Value = (byte)_armor.ActiveCount;
        }

        private void OnArmorValueChanged(float previous, float value) => RaiseArmorChanged();
        private void OnPylonCountChanged(byte previous, byte value) => RaiseArmorChanged();

        private void RaiseArmorChanged()
        {
            if (_shield) _shield.Set(_armorFraction.Value);
            ArmorChanged?.Invoke(_armorFraction.Value, _activePylons.Value);
            GameEvents.RaiseBossArmorChanged(_armorFraction.Value, _activePylons.Value);
        }

        // ---------------- Health / phases / death ----------------

        private void OnHealthChangedServer(float current, float max)
        {
            if (_dead || max <= 0f) return;
            int phase = BossDefinition.PhaseFor(current / max, _definition.Phase2HealthFraction);
            if (phase > _phase.Value && current > 0f) _phase.Value = (byte)phase;
            BreakPylonsForHealth(current / max);
        }

        // Every 25% of HP lost breaks one more standing pylon (fewer minions as the fight goes on).
        private void BreakPylonsForHealth(float fraction)
        {
            int due = BossDefinition.PylonsBrokenAt(fraction, _definition.PylonBreakStep, _pylons.Length);
            int broken = 0;
            foreach (var p in _pylons) if (!p || p.State == ArmorPylon.PylonState.Destroyed) broken++;
            for (int i = 0; i < _pylons.Length && broken < due; i++)
            {
                if (!_pylons[i] || !_pylons[i].IsActive) continue;
                _pylons[i].ServerBreak();
                broken++;
            }
        }

        private void OnPhaseChanged(byte previous, byte value)
        {
            BossEncounter.RaisePhaseChanged(value);
            if (value < 2) return;
            if (_fx) _fx.Roar(transform.position, 0.8f);
            GameEvents.RaiseNotify("The Guardian rages!", 2f);
        }

        private void OnDamaged(Health _, DamageInfo info) { if (_visual) _visual.PlayHit(); }

        private void OnDied(Health _)
        {
            Vector2 position = transform.position;
            float seconds = _definition ? _definition.DeathSequenceDuration : 3f;
            _windupEndsAt = 0f;
            foreach (var c in _colliders) if (c) c.enabled = false;
            if (_visual) _visual.PlayDeath(seconds);
            if (_shield) _shield.Set(0f);
            if (_fx) _fx.Death(position, seconds);
            BossEncounter.RaiseDeathStarted(position);

            if (!IsServer) return;
            _dead = true;
            _fighting = false;
            _cycle.Abort();
            _body.linearVelocity = Vector2.zero;
            _armor.Clear();
            PushArmor();
            foreach (var p in _pylons) if (p) p.ServerShutdown();
            StartCoroutine(FinishDeath(position, seconds));
        }

        private IEnumerator FinishDeath(Vector2 position, float seconds)
        {
            yield return new WaitForSeconds(seconds);
            BossEncounter.IsActive = false;
            BossEncounter.RaiseDefeated(position);
        }

        // ---------------- Contact damage ----------------

        private void OnCollisionStay2D(Collision2D collision)
        {
            if (!IsServer || !_fighting || _dead) return;
            var target = collision.collider.GetComponentInParent<IDamageable>();
            if (target == null || target.Team == Team.Enemy || !target.IsAlive) return;
            var key = target as Object;
            if (!key) return;
            if (_contactReadyAt.TryGetValue(key, out float readyAt) && Time.time < readyAt) return;
            _contactReadyAt[key] = Time.time + _definition.ContactCooldown;
            Vector2 dir = (Vector2)target.transform.position - Position;
            target.ApplyDamage(new DamageInfo(_definition.ContactDamage, dir, Team.Enemy, _definition.ContactKnockback));
        }

        // ---------------- IBossAttackHost actions ----------------

        /// <inheritdoc/>
        public void ShowCircleTelegraph(Vector2 center, float radius, float seconds) => CircleTelegraphClientRpc(center, radius, seconds);

        /// <inheritdoc/>
        public void ShowLineTelegraph(Vector2 from, Vector2 to, float width, float seconds) => LineTelegraphClientRpc(from, to, width, seconds);

        /// <inheritdoc/>
        public void PlayAttackAnimation(Vector2 direction) => AttackAnimClientRpc(direction);

        /// <inheritdoc/>
        public void PlayImpact(Vector2 position, float radius, float shake) => ImpactClientRpc(position, radius, shake);

        [Rpc(SendTo.ClientsAndHost)]
        private void CircleTelegraphClientRpc(Vector2 center, float radius, float seconds) { if (_fx) _fx.Circle(center, radius, seconds); }

        [Rpc(SendTo.ClientsAndHost)]
        private void LineTelegraphClientRpc(Vector2 from, Vector2 to, float width, float seconds) { if (_fx) _fx.Line(from, to, width, seconds); }

        [Rpc(SendTo.ClientsAndHost)]
        private void AttackAnimClientRpc(Vector2 direction) { if (_visual) _visual.PlayAttack(direction); }

        [Rpc(SendTo.ClientsAndHost)]
        private void ImpactClientRpc(Vector2 position, float radius, float shake)
        {
            if (_fx) _fx.Impact(position, radius, shake);
            else if (shake > 0f) GameEvents.RaiseShake(position, shake);
        }

        /// <inheritdoc/>
        public int DamageCircle(Vector2 center, float radius, float damage, float knockback, HashSet<Object> alreadyHit = null)
        {
            var hits = Physics2D.OverlapCircleAll(center, radius, Layers.Players);
            var seen = alreadyHit ?? _scratchHits;
            if (alreadyHit == null) _scratchHits.Clear();
            int count = 0;
            foreach (var col in hits)
            {
                if (col.isTrigger) continue;
                var target = col.GetComponentInParent<IDamageable>();
                if (target == null || target.Team == Team.Enemy || !target.IsAlive) continue;
                var key = target as Object;
                if (!key || !seen.Add(key)) continue;
                target.ApplyDamage(new DamageInfo(damage, (Vector2)target.transform.position - center, Team.Enemy, knockback));
                count++;
            }
            return count;
        }

        /// <inheritdoc/>
        public void FireProjectile(Vector2 position, Vector2 direction, float speed, float damage, float lifetime)
        {
            if (!_projectilePrefab) return;
            var p = Instantiate(_projectilePrefab, position, Quaternion.identity);
            p.Init(direction.normalized * speed, damage, lifetime);
            p.NetworkObject.Spawn(true);
        }

        /// <inheritdoc/>
        public void SetVelocity(Vector2 velocity) => _body.linearVelocity = velocity;

        /// <inheritdoc/>
        public float ClampDashDistance(Vector2 from, Vector2 direction, float distance)
        {
            var hit = Physics2D.CircleCast(from, _bodyRadius * 0.9f, direction, distance, Layers.MovementBlockers);
            return hit.collider ? Mathf.Max(0f, hit.distance - 0.1f) : distance;
        }

        /// <inheritdoc/>
        public void BurstPylons()
        {
            foreach (var p in _pylons) if (p && p.IsActive) p.ServerBurst();
        }
    }
}
