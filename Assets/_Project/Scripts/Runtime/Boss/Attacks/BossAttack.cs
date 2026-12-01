using UnityEngine;

namespace LastDescent.Boss
{
    /// <summary>
    /// One boss attack pattern (a stateless strategy asset). The Guardian's <see cref="AttackCycle"/> calls
    /// <see cref="OnWindup"/> (show telegraph), <see cref="OnExecute"/>, <see cref="OnTick"/> every physics step while
    /// executing, then <see cref="OnEnd"/>. Per-use data goes into the <see cref="BossAttackRun"/>.
    /// </summary>
    public abstract class BossAttack : ScriptableObject, IAttackOption
    {
        [Header("Selection")]
        [SerializeField, Min(0f)] private float _weight = 1f;
        [SerializeField, Min(0f)] private float _cooldown = 4f;
        [SerializeField, Range(1, 2)] private int _minPhase = 1;
        [SerializeField, Min(0f)] private float _minRange;
        [SerializeField, Min(0f)] private float _maxRange = 100f;

        [Header("Timing (seconds, scaled by phase/enrage tempo)")]
        [SerializeField, Min(0f)] private float _windup = 0.9f;
        [SerializeField, Min(0f)] private float _execute = 0.2f;
        [SerializeField, Min(0f)] private float _recover = 0.8f;

        /// <inheritdoc/>
        public float Weight => _weight;
        /// <inheritdoc/>
        public float Cooldown => _cooldown;
        /// <inheritdoc/>
        public int MinPhase => _minPhase;
        /// <inheritdoc/>
        public float MinRange => _minRange;
        /// <inheritdoc/>
        public float MaxRange => _maxRange;
        /// <summary>Telegraph time.</summary>
        public float Windup => _windup;
        /// <summary>Active time (a dash may override with <see cref="ExecuteDuration"/>).</summary>
        public float Execute => _execute;
        /// <summary>Punish window.</summary>
        public float Recover => _recover;

        /// <summary>Extra condition (e.g. "needs a pylon"). Default: always usable.</summary>
        public virtual bool CanUse(IBossAttackHost host) => true;

        /// <summary>Execute length for this use (after <see cref="OnWindup"/> filled the run).</summary>
        public virtual float ExecuteDuration(IBossAttackHost host, BossAttackRun run) => _execute;

        /// <summary>Aim and show the telegraph. <paramref name="windupSeconds"/> is already tempo-scaled.</summary>
        public abstract void OnWindup(IBossAttackHost host, BossAttackRun run, float windupSeconds);

        /// <summary>The attack lands.</summary>
        public abstract void OnExecute(IBossAttackHost host, BossAttackRun run);

        /// <summary>Every physics step while executing.</summary>
        public virtual void OnTick(IBossAttackHost host, BossAttackRun run, float dt) { }

        /// <summary>Execute ended (or the attack was aborted).</summary>
        public virtual void OnEnd(IBossAttackHost host, BossAttackRun run) { }
    }
}
