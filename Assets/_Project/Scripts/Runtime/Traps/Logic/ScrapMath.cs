using UnityEngine;

namespace LastDescent.Traps
{
    /// <summary>
    /// Scrap economy formulas (pure, unit-tested).
    /// Upgrading from level L to L+1 costs <c>round(buildCost × (baseFactor + stepFactor × (L − 1)))</c>.
    /// Selling refunds <c>floor(invested × refundFraction)</c>, where invested = build cost + every upgrade paid.
    /// </summary>
    public static class ScrapMath
    {
        /// <summary>Scrap to go from <paramref name="currentLevel"/> to the next level (0 for invalid levels).</summary>
        public static int UpgradeCost(int buildCost, int currentLevel, float baseFactor, float stepFactor)
        {
            if (currentLevel < 1 || buildCost <= 0) return 0;
            float factor = Mathf.Max(0f, baseFactor + stepFactor * (currentLevel - 1));
            return Mathf.RoundToInt(buildCost * factor);
        }

        /// <summary>Total scrap paid for a trap that reached <paramref name="level"/> (build + upgrades).</summary>
        public static int TotalInvested(int buildCost, int level, float baseFactor, float stepFactor)
        {
            int total = Mathf.Max(0, buildCost);
            for (int l = 1; l < level; l++) total += UpgradeCost(buildCost, l, baseFactor, stepFactor);
            return total;
        }

        /// <summary>Scrap returned when selling a trap with <paramref name="invested"/> scrap in it.</summary>
        public static int Refund(int invested, float refundFraction) =>
            Mathf.FloorToInt(Mathf.Max(0, invested) * Mathf.Clamp01(refundFraction) + 1e-4f);
    }
}
