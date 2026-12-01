using System.Collections.Generic;
using UnityEngine;

namespace LastDescent.Boss
{
    /// <summary>What an attack may ask of the boss. Implemented by <see cref="Guardian"/> (server side).</summary>
    public interface IBossAttackHost
    {
        /// <summary>Boss position.</summary>
        Vector2 Position { get; }
        /// <summary>Current target position (nearest living player), or the boss position if none.</summary>
        Vector2 TargetPosition { get; }
        /// <summary>1 or 2.</summary>
        int Phase { get; }
        /// <summary>Extra projectiles per ring for the current phase.</summary>
        int ExtraProjectiles { get; }
        /// <summary>Pylons still standing.</summary>
        int ActivePylonCount { get; }
        /// <summary>Radius of the boss body (for dashes and hit checks).</summary>
        float BodyRadius { get; }

        /// <summary>Show a red circle telegraph on every machine.</summary>
        void ShowCircleTelegraph(Vector2 center, float radius, float seconds);
        /// <summary>Show a red line telegraph on every machine.</summary>
        void ShowLineTelegraph(Vector2 from, Vector2 to, float width, float seconds);
        /// <summary>Play the attack animation toward <paramref name="direction"/> on every machine.</summary>
        void PlayAttackAnimation(Vector2 direction);
        /// <summary>Play an impact shockwave on every machine and request a shake.</summary>
        void PlayImpact(Vector2 position, float radius, float shake);

        /// <summary>Damage every player inside the circle once. <paramref name="alreadyHit"/> (optional) skips and records targets.</summary>
        int DamageCircle(Vector2 center, float radius, float damage, float knockback, HashSet<Object> alreadyHit = null);
        /// <summary>Spawn a networked projectile.</summary>
        void FireProjectile(Vector2 position, Vector2 direction, float speed, float damage, float lifetime);
        /// <summary>Set the boss velocity (dash). Movement AI is suspended while an attack runs.</summary>
        void SetVelocity(Vector2 velocity);
        /// <summary>How far the boss can dash from <paramref name="from"/> along <paramref name="direction"/> before hitting a wall.</summary>
        float ClampDashDistance(Vector2 from, Vector2 direction, float distance);
        /// <summary>Make every standing pylon burst-spawn minions.</summary>
        void BurstPylons();
    }

    /// <summary>Per-use scratch data of an attack (attacks are shared assets and must stay stateless).</summary>
    public sealed class BossAttackRun
    {
        /// <summary>Where the attack lands / points.</summary>
        public Vector2 AimPoint;
        /// <summary>Normalised attack direction.</summary>
        public Vector2 Direction;
        /// <summary>Start position of the boss.</summary>
        public Vector2 Origin;
        /// <summary>Generic distance (dash length…).</summary>
        public float Distance;
        /// <summary>Seconds since Execute started.</summary>
        public float ExecuteElapsed;
        /// <summary>Generic counter (waves fired…).</summary>
        public int Counter;
        /// <summary>Targets already hit during this use.</summary>
        public readonly HashSet<Object> Hit = new();

        /// <summary>Reset before reuse.</summary>
        public void Clear()
        {
            AimPoint = Direction = Origin = Vector2.zero;
            Distance = ExecuteElapsed = 0f;
            Counter = 0;
            Hit.Clear();
        }
    }
}
