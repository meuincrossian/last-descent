namespace LastDescent.Enemies
{
    /// <summary>
    /// What the enemy state machine can see and do. <see cref="Enemy"/> implements it with
    /// physics, NavMesh and networking; tests implement it with plain fields.
    /// </summary>
    public interface IEnemyContext
    {
        /// <summary>False once HP reached 0.</summary>
        bool IsAlive { get; }
        /// <summary>True while a status effect stuns the enemy.</summary>
        bool IsStunned { get; }
        /// <summary>A living target is selected.</summary>
        bool HasTarget { get; }
        /// <summary>A goal transform exists to march toward (corridor pressure).</summary>
        bool HasGoal { get; }
        /// <summary>Target is close enough (and visible, for ranged) to start an attack.</summary>
        bool TargetInAttackRange { get; }
        /// <summary>Attack cooldown has elapsed.</summary>
        bool AttackReady { get; }
        /// <summary>Telegraph length (s).</summary>
        float Windup { get; }
        /// <summary>Pause after the strike (s).</summary>
        float Recover { get; }
        /// <summary>Corpse time before despawn (s).</summary>
        float DeathDuration { get; }

        /// <summary>Re-select the best target. Returns <see cref="HasTarget"/>.</summary>
        bool RefreshTarget();
        /// <summary>Steer toward the target.</summary>
        void MoveToTarget();
        /// <summary>Steer toward the goal.</summary>
        void MoveToGoal();
        /// <summary>Brake to a stop.</summary>
        void StopMoving();
        /// <summary>Turn to face the target.</summary>
        void FaceTarget();
        /// <summary>Start the telegraph (attack animation, tint).</summary>
        void BeginWindup();
        /// <summary>Deal the hit / fire projectiles and start the cooldown.</summary>
        void Strike();
        /// <summary>End the telegraph.</summary>
        void EndAttack();
        /// <summary>Stop steering so knockback can play out; play the hit animation.</summary>
        void Stagger();
        /// <summary>Death: rewards, loot, death animation.</summary>
        void OnDied();
        /// <summary>Remove the enemy from the game.</summary>
        void Despawn();
    }
}
