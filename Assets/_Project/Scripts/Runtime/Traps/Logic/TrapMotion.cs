using UnityEngine;

namespace LastDescent.Traps
{
    /// <summary>
    /// Time-driven motion curves shared by server and clients. Traps evaluate these with the
    /// network server time, so every machine shows the same pose without syncing transforms.
    /// </summary>
    public static class TrapMotion
    {
        /// <summary>
        /// How far spikes are out (0..1) at time <paramref name="t"/> in a cycle of <paramref name="period"/> seconds:
        /// rise over <paramref name="riseTime"/>, stay out until <paramref name="upTime"/>, sink over <paramref name="riseTime"/>.
        /// </summary>
        public static float SpikeExtension(float t, float period, float upTime, float riseTime)
        {
            if (period <= 0f) return 0f;
            t = Mathf.Repeat(t, period);
            riseTime = Mathf.Max(0.0001f, riseTime);
            if (t < riseTime) return t / riseTime;
            if (t < upTime) return 1f;
            if (t < upTime + riseTime) return 1f - (t - upTime) / riseTime;
            return 0f;
        }

        /// <summary>
        /// Horizontal offset of a saw blade from the rail centre: ping-pongs over (railLength − 1) cells
        /// at <paramref name="speed"/> cells/s, easing in and out at the ends.
        /// </summary>
        public static float SawOffset(float t, float speed, float railLength)
        {
            float travel = Mathf.Max(0f, railLength - 1f);
            if (travel <= 0f) return 0f;
            float u = Mathf.PingPong(t * speed / travel, 1f);
            return (Mathf.SmoothStep(0f, 1f, u) - 0.5f) * travel;
        }
    }
}
