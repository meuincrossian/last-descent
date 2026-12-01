using System;

namespace LastDescent.Boss
{
    /// <summary>States of the boss attack loop.</summary>
    public enum AttackState : byte
    {
        /// <summary>Walking toward the target; when the idle time runs out the boss chooses an attack.</summary>
        Idle = 0,
        /// <summary>Telegraph shown, attack not yet dangerous.</summary>
        Windup = 1,
        /// <summary>The attack happens.</summary>
        Execute = 2,
        /// <summary>Punish window after the attack.</summary>
        Recover = 3,
    }

    /// <summary>
    /// Timer-driven state machine Idle → (choose) → Windup → Execute → Recover → Idle.
    /// The owner decides what to attack when <see cref="WantsChoice"/> is true and calls <see cref="Begin"/>.
    /// Pure C# for unit tests.
    /// </summary>
    public sealed class AttackCycle
    {
        private float _duration;
        private float _windup, _execute, _recover;

        /// <summary>Current state.</summary>
        public AttackState State { get; private set; } = AttackState.Idle;
        /// <summary>Seconds spent in the current state.</summary>
        public float TimeInState { get; private set; }
        /// <summary>Length of the current state.</summary>
        public float StateDuration => _duration;
        /// <summary>True when idle time is over and the owner should choose an attack.</summary>
        public bool WantsChoice => State == AttackState.Idle && TimeInState >= _duration;

        /// <summary>Raised on every state change. Args: previous, next.</summary>
        public event Action<AttackState, AttackState> StateChanged;

        /// <summary>Go (back) to Idle for <paramref name="seconds"/>.</summary>
        public void StartIdle(float seconds) => Enter(AttackState.Idle, seconds);

        /// <summary>Start an attack with the given phase lengths (seconds). Only valid while Idle.</summary>
        public bool Begin(float windup, float execute, float recover)
        {
            if (State != AttackState.Idle) return false;
            _windup = Math.Max(0f, windup);
            _execute = Math.Max(0f, execute);
            _recover = Math.Max(0f, recover);
            Enter(AttackState.Windup, _windup);
            return true;
        }

        /// <summary>Cut the current attack short and go idle (boss died, stunned…).</summary>
        public void Abort(float idleSeconds = 0f) => Enter(AttackState.Idle, idleSeconds);

        /// <summary>Advance by <paramref name="dt"/>. May pass through several states in one call if they are short.
        /// <paramref name="idleAfterRecover"/> is the idle time used when Recover ends.</summary>
        public void Tick(float dt, float idleAfterRecover)
        {
            TimeInState += dt;
            // Loop so zero-length states chain within one tick; Idle waits for the owner's choice.
            for (int guard = 0; guard < 4 && State != AttackState.Idle && TimeInState >= _duration; guard++)
            {
                float overflow = TimeInState - _duration;
                switch (State)
                {
                    case AttackState.Windup: Enter(AttackState.Execute, _execute); break;
                    case AttackState.Execute: Enter(AttackState.Recover, _recover); break;
                    case AttackState.Recover: Enter(AttackState.Idle, idleAfterRecover); break;
                }
                TimeInState = overflow;
            }
        }

        private void Enter(AttackState next, float duration)
        {
            var previous = State;
            State = next;
            _duration = Math.Max(0f, duration);
            TimeInState = 0f;
            StateChanged?.Invoke(previous, next);
        }
    }
}
