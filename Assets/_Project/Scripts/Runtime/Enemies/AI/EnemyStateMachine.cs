using System;

namespace LastDescent.Enemies
{
    /// <summary>
    /// Small finite state machine for one enemy. Global rules (death, stun) are checked here;
    /// everything else lives in the states. Pure C# so it is unit-testable.
    /// </summary>
    public sealed class EnemyStateMachine
    {
        private readonly IEnemyContext _ctx;

        /// <summary>Waiting for a target.</summary>
        public IdleState Idle { get; }
        /// <summary>Walking to the target / goal.</summary>
        public ChaseState Chase { get; }
        /// <summary>Attacking.</summary>
        public AttackState Attack { get; }
        /// <summary>Staggered.</summary>
        public StunnedState Stunned { get; }
        /// <summary>Dead.</summary>
        public DeadState Dead { get; }

        /// <summary>Active state.</summary>
        public EnemyState Current { get; private set; }

        /// <summary>Raised after a transition. Args: previous, next.</summary>
        public event Action<EnemyState, EnemyState> Changed;

        /// <summary>Create the machine; it starts in <see cref="Idle"/>.</summary>
        public EnemyStateMachine(IEnemyContext ctx)
        {
            _ctx = ctx;
            Idle = new IdleState(this, ctx);
            Chase = new ChaseState(this, ctx);
            Attack = new AttackState(this, ctx);
            Stunned = new StunnedState(this, ctx);
            Dead = new DeadState(this, ctx);
            ChangeState(Idle);
        }

        /// <summary>Advance the AI by <paramref name="dt"/> seconds.</summary>
        public void Tick(float dt)
        {
            if (!_ctx.IsAlive && Current != Dead) ChangeState(Dead);
            else if (_ctx.IsStunned && Current != Stunned && Current != Dead) Stun(0f);
            Current.TickInternal(dt);
        }

        /// <summary>Stagger for at least <paramref name="seconds"/> (ignored once dead).</summary>
        public void Stun(float seconds)
        {
            if (Current == Dead) return;
            if (Current == Stunned) { Stunned.Duration = Math.Max(Stunned.Duration, Stunned.TimeInState + seconds); return; }
            Stunned.Duration = seconds;
            ChangeState(Stunned);
        }

        /// <summary>Switch states (Exit old → Enter new).</summary>
        public void ChangeState(EnemyState next)
        {
            if (next == null || next == Current) return;
            var previous = Current;
            previous?.Exit();
            Current = next;
            next.EnterInternal();
            Changed?.Invoke(previous, next);
        }
    }
}
