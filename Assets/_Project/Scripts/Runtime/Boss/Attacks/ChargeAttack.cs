using UnityEngine;

namespace LastDescent.Boss
{
    /// <summary>Telegraphed straight dash toward the target. Hits each player once on the way.</summary>
    [CreateAssetMenu(menuName = "LastDescent/Boss/Attacks/Charge", fileName = "Attack_Charge")]
    public class ChargeAttack : BossAttack
    {
        [SerializeField, Min(0.5f)] private float _distance = 10f;
        [SerializeField, Min(0.5f)] private float _speed = 16f;
        [SerializeField, Min(1f)] private float _phase2SpeedScale = 1.2f;
        [SerializeField, Min(0f)] private float _damage = 30f;
        [SerializeField, Min(0f)] private float _knockback = 14f;
        [SerializeField, Range(0f, 1f)] private float _endShake = 0.5f;

        private float Speed(IBossAttackHost host) => host.Phase >= 2 ? _speed * _phase2SpeedScale : _speed;

        /// <inheritdoc/>
        public override float ExecuteDuration(IBossAttackHost host, BossAttackRun run) => run.Distance / Speed(host);

        /// <inheritdoc/>
        public override void OnWindup(IBossAttackHost host, BossAttackRun run, float windupSeconds)
        {
            Vector2 toTarget = host.TargetPosition - host.Position;
            run.Direction = toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized : Vector2.down;
            run.Origin = host.Position;
            run.Distance = host.ClampDashDistance(run.Origin, run.Direction, _distance);
            run.AimPoint = run.Origin + run.Direction * run.Distance;
            host.ShowLineTelegraph(run.Origin, run.AimPoint, host.BodyRadius * 2f, windupSeconds);
        }

        /// <inheritdoc/>
        public override void OnExecute(IBossAttackHost host, BossAttackRun run)
        {
            host.PlayAttackAnimation(run.Direction);
            host.SetVelocity(run.Direction * Speed(host));
        }

        /// <inheritdoc/>
        public override void OnTick(IBossAttackHost host, BossAttackRun run, float dt)
        {
            host.SetVelocity(run.Direction * Speed(host));
            host.DamageCircle(host.Position, host.BodyRadius * 1.1f, _damage, _knockback, run.Hit);
        }

        /// <inheritdoc/>
        public override void OnEnd(IBossAttackHost host, BossAttackRun run)
        {
            host.SetVelocity(Vector2.zero);
            host.PlayImpact(host.Position, host.BodyRadius * 1.5f, _endShake);
        }
    }
}
