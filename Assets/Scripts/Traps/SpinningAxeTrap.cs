using System.Collections.Generic;
using UnityEngine;

namespace AncientDungeon.Traps
{
    /// <summary>A double-headed axe spinning on a post; both blades hurt anything in their sweep.</summary>
    public class SpinningAxeTrap : TrapBase
    {
        public Transform arm;
        public float degreesPerSecond = 220f;
        [Tooltip("Distance from the post to the middle of each blade.")]
        public float bladeDistance = 1.45f;
        public float bladeRadius = 0.45f;
        public float damage = 12f;
        public float hitCooldown = 0.5f;

        readonly List<Health> _hits = new();

        void Update()
        {
            arm.Rotate(0f, 0f, -degreesPerSecond * Time.deltaTime);
            foreach (float side in new[] { 1f, -1f })
            {
                Vector2 blade = arm.position + arm.right * (bladeDistance * side);
                OverlapCircle(blade, bladeRadius, _hits);
                foreach (var h in _hits) Hit(h, damage, hitCooldown);
            }
        }

        void OnDrawGizmosSelected()
        {
            if (!arm) return;
            Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.5f);
            Gizmos.DrawWireSphere(arm.position, bladeDistance + bladeRadius);
        }
    }
}
