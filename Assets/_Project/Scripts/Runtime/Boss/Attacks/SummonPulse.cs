using UnityEngine;

namespace LastDescent.Boss
{
    /// <summary>The boss roars and every standing pylon burst-spawns minions. Only used while a pylon stands.</summary>
    [CreateAssetMenu(menuName = "LastDescent/Boss/Attacks/Summon Pulse", fileName = "Attack_SummonPulse")]
    public class SummonPulse : BossAttack
    {
        [SerializeField, Min(0f)] private float _telegraphRadius = 2.5f;
        [SerializeField, Range(0f, 1f)] private float _shake = 0.4f;

        /// <inheritdoc/>
        public override bool CanUse(IBossAttackHost host) => host.ActivePylonCount > 0;

        /// <inheritdoc/>
        public override void OnWindup(IBossAttackHost host, BossAttackRun run, float windupSeconds)
        {
            run.Direction = Vector2.down;
            host.ShowCircleTelegraph(host.Position, _telegraphRadius, windupSeconds);
        }

        /// <inheritdoc/>
        public override void OnExecute(IBossAttackHost host, BossAttackRun run)
        {
            host.PlayAttackAnimation(run.Direction);
            host.PlayImpact(host.Position, _telegraphRadius, _shake);
            host.BurstPylons();
        }
    }
}
