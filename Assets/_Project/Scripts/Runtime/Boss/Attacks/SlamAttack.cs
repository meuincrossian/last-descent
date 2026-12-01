using UnityEngine;

namespace LastDescent.Boss
{
    /// <summary>Telegraphed circle AoE: the boss slams the ground at (or toward) the target.</summary>
    [CreateAssetMenu(menuName = "LastDescent/Boss/Attacks/Slam", fileName = "Attack_Slam")]
    public class SlamAttack : BossAttack
    {
        [SerializeField, Min(0.1f)] private float _radius = 3f;
        [Tooltip("How far from the boss the slam centre may be placed.")]
        [SerializeField, Min(0f)] private float _reach = 3.5f;
        [SerializeField, Min(0f)] private float _damage = 28f;
        [SerializeField, Min(0f)] private float _knockback = 10f;
        [SerializeField, Range(0f, 1f)] private float _shake = 0.7f;
        [Tooltip("Radius multiplier in phase 2.")]
        [SerializeField, Min(1f)] private float _phase2RadiusScale = 1.25f;

        private float Radius(IBossAttackHost host) => host.Phase >= 2 ? _radius * _phase2RadiusScale : _radius;

        /// <inheritdoc/>
        public override void OnWindup(IBossAttackHost host, BossAttackRun run, float windupSeconds)
        {
            Vector2 toTarget = host.TargetPosition - host.Position;
            run.AimPoint = host.Position + Vector2.ClampMagnitude(toTarget, _reach);
            run.Direction = toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized : Vector2.down;
            host.ShowCircleTelegraph(run.AimPoint, Radius(host), windupSeconds);
        }

        /// <inheritdoc/>
        public override void OnExecute(IBossAttackHost host, BossAttackRun run)
        {
            float r = Radius(host);
            host.PlayAttackAnimation(run.Direction);
            host.PlayImpact(run.AimPoint, r, _shake);
            host.DamageCircle(run.AimPoint, r, _damage, _knockback, run.Hit);
        }
    }
}
