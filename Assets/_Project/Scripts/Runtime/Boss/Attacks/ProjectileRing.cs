using UnityEngine;

namespace LastDescent.Boss
{
    /// <summary>Radial volley of <see cref="BossProjectile"/>s, optionally in several rotated waves. Phase 2 adds projectiles.</summary>
    [CreateAssetMenu(menuName = "LastDescent/Boss/Attacks/Projectile Ring", fileName = "Attack_ProjectileRing")]
    public class ProjectileRing : BossAttack
    {
        [SerializeField, Min(1)] private int _count = 12;
        [SerializeField, Min(1)] private int _waves = 2;
        [SerializeField, Min(0f)] private float _waveInterval = 0.35f;
        [Tooltip("Degrees each wave is rotated so gaps move.")]
        [SerializeField] private float _waveRotation = 15f;
        [SerializeField, Min(0.1f)] private float _speed = 6f;
        [SerializeField, Min(0f)] private float _damage = 14f;
        [SerializeField, Min(0.1f)] private float _lifetime = 4f;
        [SerializeField, Min(0f)] private float _telegraphRadius = 1.8f;

        /// <inheritdoc/>
        public override float ExecuteDuration(IBossAttackHost host, BossAttackRun run) => Mathf.Max(Execute, (_waves - 1) * _waveInterval + 0.05f);

        /// <inheritdoc/>
        public override void OnWindup(IBossAttackHost host, BossAttackRun run, float windupSeconds)
        {
            Vector2 toTarget = host.TargetPosition - host.Position;
            run.Direction = toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized : Vector2.down;
            host.ShowCircleTelegraph(host.Position, _telegraphRadius, windupSeconds);
        }

        /// <inheritdoc/>
        public override void OnExecute(IBossAttackHost host, BossAttackRun run)
        {
            host.PlayAttackAnimation(run.Direction);
            FireWave(host, run);
        }

        /// <inheritdoc/>
        public override void OnTick(IBossAttackHost host, BossAttackRun run, float dt)
        {
            if (run.Counter < _waves && run.ExecuteElapsed >= run.Counter * _waveInterval) FireWave(host, run);
        }

        private void FireWave(IBossAttackHost host, BossAttackRun run)
        {
            int count = _count + host.ExtraProjectiles;
            float start = Mathf.Atan2(run.Direction.y, run.Direction.x) * Mathf.Rad2Deg + run.Counter * _waveRotation;
            for (int i = 0; i < count; i++)
            {
                float angle = (start + 360f * i / count) * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                host.FireProjectile(host.Position + dir * host.BodyRadius, dir, _speed, _damage, _lifetime);
            }
            run.Counter++;
        }
    }
}
