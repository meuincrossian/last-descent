using System;
using UnityEngine;

namespace LastDescent.Enemies
{
    /// <summary>How a ranged enemy fires.</summary>
    [Serializable]
    public class ProjectileSettings
    {
        [Tooltip("Non-networked projectile prefab (pooled). The server copy deals damage, client copies are cosmetic.")]
        public EnemyProjectile Prefab;
        [Min(0.1f)] public float Speed = 8f;
        [Min(0.1f)] public float Lifetime = 2f;
        [Min(1)] public int Count = 1;
        [Tooltip("Total fan angle when Count > 1.")]
        [Range(0f, 90f)] public float SpreadDegrees;
        [Tooltip("Spawn offset from the enemy's feet (roughly the hands).")]
        public Vector2 MuzzleOffset = new(0f, 0.45f);
    }
}
