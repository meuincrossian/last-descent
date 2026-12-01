using UnityEngine;

namespace LastDescent.FX
{
    /// <summary>
    /// Pure low-health state with hysteresis (enter below <see cref="Threshold"/>, leave above
    /// threshold + hysteresis) and the pulsing vignette weight.
    /// </summary>
    public sealed class LowHealthRules
    {
        /// <summary>Health fraction below which the warning starts (default 0.3).</summary>
        public float Threshold { get; }
        /// <summary>Extra margin needed to leave the low state.</summary>
        public float Hysteresis { get; }
        /// <summary>True while in the low-health state.</summary>
        public bool IsLow { get; private set; }

        /// <summary>Create with thresholds.</summary>
        public LowHealthRules(float threshold = 0.3f, float hysteresis = 0.03f)
        {
            Threshold = Mathf.Clamp01(threshold);
            Hysteresis = Mathf.Max(0f, hysteresis);
        }

        /// <summary>Update with the current HP fraction. Dead (alive = false) is never "low". Returns <see cref="IsLow"/>.</summary>
        public bool Update(float fraction, bool alive)
        {
            if (!alive || fraction <= 0f) IsLow = false;
            else if (IsLow) IsLow = fraction < Threshold + Hysteresis;
            else IsLow = fraction < Threshold;
            return IsLow;
        }

        /// <summary>
        /// Vignette weight 0..1 at <paramref name="time"/>: stronger and faster the lower the HP.
        /// Returns 0 when not low.
        /// </summary>
        public float PulseWeight(float fraction, float time, float pulseSpeed = 4f)
        {
            if (!IsLow || Threshold <= 0f) return 0f;
            float severity = 1f - Mathf.Clamp01(fraction / Threshold);
            float baseWeight = Mathf.Lerp(0.45f, 1f, severity);
            float pulse = 0.5f + 0.5f * Mathf.Sin(time * pulseSpeed * (1f + severity));
            return Mathf.Clamp01(baseWeight * Mathf.Lerp(0.6f, 1f, pulse));
        }
    }
}
