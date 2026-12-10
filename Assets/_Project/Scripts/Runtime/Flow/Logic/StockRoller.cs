using System;
using System.Collections.Generic;
using LastDescent.Core;

namespace LastDescent.Flow
{
    /// <summary>Seeded random picks for trader stock and chest contents. Pure C#.</summary>
    public static class StockRoller
    {
        /// <summary>
        /// Pick up to <paramref name="count"/> distinct entries by weight. If <paramref name="mustInclude"/> is given
        /// and the pool has a matching entry, the first slot is guaranteed to be one (e.g. a potion at the trader).
        /// Same seed + same pool = same result.
        /// </summary>
        public static List<T> Roll<T>(IReadOnlyList<T> pool, Func<T, float> weight, int count, int seed,
            Func<T, bool> mustInclude = null)
        {
            var result = new List<T>(count);
            if (pool == null || pool.Count == 0 || count <= 0) return result;
            var rng = new Random(seed);
            var remaining = new List<T>(pool);

            if (mustInclude != null)
            {
                var forced = remaining.FindAll(x => mustInclude(x));
                if (forced.Count > 0)
                {
                    var pick = WeightedRandom.Pick(forced, x => Math.Max(0.0001f, weight(x)), rng);
                    result.Add(pick);
                    remaining.Remove(pick);
                }
            }

            result.AddRange(WeightedRandom.PickDistinct(remaining, weight, count - result.Count, rng));
            return result;
        }
    }
}
