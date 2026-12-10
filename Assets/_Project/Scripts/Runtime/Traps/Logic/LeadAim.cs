using UnityEngine;

namespace LastDescent.Traps
{
    /// <summary>Lead-aim solver: where to shoot so a constant-speed projectile meets a constant-velocity target.</summary>
    public static class LeadAim
    {
        private const float Epsilon = 1e-5f;

        /// <summary>
        /// Interception point for a projectile fired from <paramref name="shooter"/> at <paramref name="projectileSpeed"/>
        /// toward a target at <paramref name="target"/> moving with <paramref name="targetVelocity"/>.
        /// Falls back to the target's current position when no interception is possible.
        /// </summary>
        public static Vector2 InterceptPoint(Vector2 shooter, Vector2 target, Vector2 targetVelocity, float projectileSpeed)
        {
            return TryInterceptTime(shooter, target, targetVelocity, projectileSpeed, out float t)
                ? target + targetVelocity * t
                : target;
        }

        /// <summary>Smallest positive time at which the projectile can reach the target. False if none.</summary>
        public static bool TryInterceptTime(Vector2 shooter, Vector2 target, Vector2 targetVelocity, float projectileSpeed, out float time)
        {
            time = 0f;
            if (projectileSpeed <= Epsilon) return false;
            Vector2 d = target - shooter;
            // |d + v t| = s t  →  (v·v − s²) t² + 2 (d·v) t + d·d = 0
            float a = Vector2.Dot(targetVelocity, targetVelocity) - projectileSpeed * projectileSpeed;
            float b = 2f * Vector2.Dot(d, targetVelocity);
            float c = Vector2.Dot(d, d);
            if (c <= Epsilon) return true; // already on top of it

            if (Mathf.Abs(a) < Epsilon)
            {
                if (Mathf.Abs(b) < Epsilon) return false;
                float tl = -c / b;
                if (tl <= 0f) return false;
                time = tl;
                return true;
            }

            float disc = b * b - 4f * a * c;
            if (disc < 0f) return false;
            float sq = Mathf.Sqrt(disc);
            float t1 = (-b - sq) / (2f * a), t2 = (-b + sq) / (2f * a);
            float best = float.MaxValue;
            if (t1 > 0f) best = t1;
            if (t2 > 0f && t2 < best) best = t2;
            if (best == float.MaxValue) return false;
            time = best;
            return true;
        }
    }
}
