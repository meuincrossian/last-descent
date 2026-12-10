using System;

namespace LastDescent.Enemies
{
    /// <summary>Difficulty buckets an enemy can appear in. Flags: one enemy may fit several tiers.</summary>
    [Flags]
    public enum EnemyTier
    {
        None = 0,
        Easy = 1 << 0,
        Medium = 1 << 1,
        Hard = 1 << 2,
        BossMinion = 1 << 3,
    }

    /// <summary>How an enemy delivers its attack.</summary>
    public enum EnemyAttackType
    {
        /// <summary>Hit everything in a short arc in front of the enemy.</summary>
        Melee = 0,
        /// <summary>Fire <see cref="EnemyProjectile"/>s at the target.</summary>
        Ranged = 1,
    }
}
