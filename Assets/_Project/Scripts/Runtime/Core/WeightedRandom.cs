using System;
using System.Collections.Generic;

namespace LastDescent.Core
{
    /// <summary>Weighted random picks. Pure C# so it is unit-testable with a seeded <see cref="Random"/>.</summary>
    public static class WeightedRandom
    {
        /// <summary>Pick one element using <paramref name="weight"/>. Returns default if the list is empty or all weights are zero.</summary>
        public static T Pick<T>(IReadOnlyList<T> items, Func<T, float> weight, Random rng)
        {
            float total = 0f;
            for (int i = 0; i < items.Count; i++) total += Math.Max(0f, weight(items[i]));
            if (total <= 0f) return default;

            double roll = rng.NextDouble() * total;
            for (int i = 0; i < items.Count; i++)
            {
                roll -= Math.Max(0f, weight(items[i]));
                if (roll < 0) return items[i];
            }
            return items[items.Count - 1];
        }

        /// <summary>Pick <paramref name="count"/> distinct elements (fewer if the list is smaller).</summary>
        public static List<T> PickDistinct<T>(IReadOnlyList<T> items, Func<T, float> weight, int count, Random rng)
        {
            var pool = new List<T>(items);
            var result = new List<T>(count);
            while (result.Count < count && pool.Count > 0)
            {
                var pick = Pick(pool, weight, rng);
                if (pick == null) break;
                result.Add(pick);
                pool.Remove(pick);
            }
            return result;
        }
    }
}
