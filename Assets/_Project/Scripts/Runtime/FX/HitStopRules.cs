using System;
using UnityEngine;

namespace LastDescent.FX
{
    /// <summary>Thresholds deciding when a hit freezes the local view.</summary>
    [Serializable]
    public struct HitStopThresholds
    {
        /// <summary>A hit removing at least this fraction of max HP counts as "big".</summary>
        [Range(0f, 1f)] public float BigHitFraction;
        /// <summary>Freeze length for any other landed hit (real seconds; keep tiny so rapid fire doesn't stutter).</summary>
        [Min(0f)] public float SmallHitSeconds;
        /// <summary>Freeze length for a big hit (real seconds).</summary>
        [Min(0f)] public float BigHitSeconds;
        /// <summary>Freeze length for a kill.</summary>
        [Min(0f)] public float KillSeconds;
        /// <summary>Crits always count as big hits.</summary>
        public bool CritIsBig;
        /// <summary>Only freeze when the local player dealt or took the hit.</summary>
        public bool OnlyLocalPlayer;

        /// <summary>Sensible defaults.</summary>
        public static HitStopThresholds Default => new()
        {
            BigHitFraction = 0.25f, SmallHitSeconds = 0.025f, BigHitSeconds = 0.09f, KillSeconds = 0.12f, CritIsBig = true, OnlyLocalPlayer = true,
        };
    }

    /// <summary>Pure hit-stop decision.</summary>
    public static class HitStopRules
    {
        /// <summary>Seconds to freeze for this hit (0 = none).</summary>
        public static float Duration(in HitStopThresholds t, float damage, float maxHealth, bool critical, bool killed, bool involvesLocalPlayer)
        {
            if (t.OnlyLocalPlayer && !involvesLocalPlayer) return 0f;
            if (killed) return t.KillSeconds;
            if (damage <= 0f) return 0f;
            float fraction = maxHealth > 0f ? damage / maxHealth : 1f;
            bool big = fraction >= t.BigHitFraction || (critical && t.CritIsBig);
            return big ? t.BigHitSeconds : t.SmallHitSeconds;
        }
    }
}
