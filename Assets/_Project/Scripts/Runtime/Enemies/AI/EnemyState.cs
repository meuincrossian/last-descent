namespace LastDescent.Enemies
{
    /// <summary>Base class for one enemy AI state. Pure C#; driven by <see cref="EnemyStateMachine"/>.</summary>
    public abstract class EnemyState
    {
        /// <summary>The owning machine (for transitions).</summary>
        protected readonly EnemyStateMachine Machine;
        /// <summary>The enemy being controlled.</summary>
        protected readonly IEnemyContext Ctx;

        /// <summary>Seconds since <see cref="Enter"/>.</summary>
        public float TimeInState { get; private set; }

        /// <summary>Create a state bound to a machine and context.</summary>
        protected EnemyState(EnemyStateMachine machine, IEnemyContext ctx)
        {
            Machine = machine;
            Ctx = ctx;
        }

        internal void EnterInternal() { TimeInState = 0f; Enter(); }
        internal void TickInternal(float dt) { TimeInState += dt; Tick(dt); }

        /// <summary>Called when the state becomes active.</summary>
        protected virtual void Enter() { }
        /// <summary>Called every AI tick while active.</summary>
        protected abstract void Tick(float dt);
        /// <summary>Called when leaving the state.</summary>
        public virtual void Exit() { }
    }

    /// <summary>Shared target-refresh timer for states that look for players.</summary>
    public abstract class SeekingState : EnemyState
    {
        /// <summary>Seconds between target searches.</summary>
        public const float RetargetInterval = 0.3f;
        private float _retargetIn;

        /// <inheritdoc/>
        protected SeekingState(EnemyStateMachine machine, IEnemyContext ctx) : base(machine, ctx) { }

        /// <inheritdoc/>
        protected override void Enter() => _retargetIn = 0f;

        /// <summary>Refresh the target when the timer runs out.</summary>
        protected void UpdateTargeting(float dt)
        {
            _retargetIn -= dt;
            if (_retargetIn > 0f) return;
            _retargetIn = RetargetInterval;
            Ctx.RefreshTarget();
        }
    }

    /// <summary>Waits until there is a target or a goal.</summary>
    public sealed class IdleState : SeekingState
    {
        /// <inheritdoc/>
        public IdleState(EnemyStateMachine machine, IEnemyContext ctx) : base(machine, ctx) { }

        /// <inheritdoc/>
        protected override void Enter() { base.Enter(); Ctx.StopMoving(); }

        /// <inheritdoc/>
        protected override void Tick(float dt)
        {
            UpdateTargeting(dt);
            if (Ctx.HasTarget || Ctx.HasGoal) Machine.ChangeState(Machine.Chase);
        }
    }

    /// <summary>Walks to the target (or the goal) and starts attacks when in range.</summary>
    public sealed class ChaseState : SeekingState
    {
        /// <inheritdoc/>
        public ChaseState(EnemyStateMachine machine, IEnemyContext ctx) : base(machine, ctx) { }

        /// <inheritdoc/>
        protected override void Tick(float dt)
        {
            UpdateTargeting(dt);
            if (Ctx.HasTarget)
            {
                if (!Ctx.TargetInAttackRange) { Ctx.MoveToTarget(); return; }
                if (Ctx.AttackReady) { Machine.ChangeState(Machine.Attack); return; }
                Ctx.StopMoving();
                Ctx.FaceTarget();
            }
            else if (Ctx.HasGoal) Ctx.MoveToGoal();
            else Machine.ChangeState(Machine.Idle);
        }
    }

    /// <summary>Phases of one attack.</summary>
    public enum AttackPhase { Windup, Strike, Recover }

    /// <summary>Windup (telegraph) → strike → recover, then back to chasing.</summary>
    public sealed class AttackState : EnemyState
    {
        /// <summary>Current phase.</summary>
        public AttackPhase Phase { get; private set; }
        private float _phaseTime;

        /// <inheritdoc/>
        public AttackState(EnemyStateMachine machine, IEnemyContext ctx) : base(machine, ctx) { }

        /// <inheritdoc/>
        protected override void Enter()
        {
            Phase = AttackPhase.Windup;
            _phaseTime = 0f;
            Ctx.StopMoving();
            Ctx.FaceTarget();
            Ctx.BeginWindup();
        }

        /// <inheritdoc/>
        protected override void Tick(float dt)
        {
            _phaseTime += dt;
            switch (Phase)
            {
                case AttackPhase.Windup:
                    if (Ctx.HasTarget) Ctx.FaceTarget();
                    if (_phaseTime < Ctx.Windup) return;
                    Phase = AttackPhase.Strike;
                    Ctx.Strike();
                    Phase = AttackPhase.Recover;
                    _phaseTime = 0f;
                    return;
                case AttackPhase.Recover:
                    if (_phaseTime >= Ctx.Recover) Machine.ChangeState(Machine.Chase);
                    return;
            }
        }

        /// <inheritdoc/>
        public override void Exit() => Ctx.EndAttack();
    }

    /// <summary>Staggered by a big hit or a stun effect; knockback plays out.</summary>
    public sealed class StunnedState : EnemyState
    {
        /// <summary>Minimum seconds to stay staggered.</summary>
        public float Duration { get; set; }

        /// <inheritdoc/>
        public StunnedState(EnemyStateMachine machine, IEnemyContext ctx) : base(machine, ctx) { }

        /// <inheritdoc/>
        protected override void Enter() => Ctx.Stagger();

        /// <inheritdoc/>
        protected override void Tick(float dt)
        {
            if (TimeInState >= Duration && !Ctx.IsStunned) Machine.ChangeState(Machine.Chase);
        }
    }

    /// <summary>Plays death, grants rewards once, then despawns after the corpse time.</summary>
    public sealed class DeadState : EnemyState
    {
        private bool _despawned;

        /// <inheritdoc/>
        public DeadState(EnemyStateMachine machine, IEnemyContext ctx) : base(machine, ctx) { }

        /// <inheritdoc/>
        protected override void Enter()
        {
            _despawned = false;
            Ctx.StopMoving();
            Ctx.OnDied();
        }

        /// <inheritdoc/>
        protected override void Tick(float dt)
        {
            if (_despawned || TimeInState < Ctx.DeathDuration) return;
            _despawned = true;
            Ctx.Despawn();
        }
    }
}
