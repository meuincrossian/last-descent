using UnityEngine;

namespace LastDescent.CameraSystem
{
    /// <summary>Pure math for camera shake strength (testable without a scene).</summary>
    public static class ShakeMath
    {
        /// <summary>
        /// Strength felt by a listener <paramref name="distance"/> units away from the source.
        /// Quadratic falloff to zero at <paramref name="radius"/>; radius &lt;= 0 disables falloff.
        /// </summary>
        public static float Attenuate(float strength, float distance, float radius)
        {
            float s = Mathf.Clamp01(strength);
            if (radius <= 0f) return s;
            float k = 1f - Mathf.Clamp01(Mathf.Abs(distance) / radius);
            return s * k * k;
        }

        /// <summary>Impulse force for an attenuated 0..1 strength (eased so small shakes stay subtle).</summary>
        public static float Force(float attenuatedStrength, float maxForce)
        {
            float s = Mathf.Clamp01(attenuatedStrength);
            return Mathf.Max(0f, maxForce) * s * (0.5f + 0.5f * s);
        }
    }
}
