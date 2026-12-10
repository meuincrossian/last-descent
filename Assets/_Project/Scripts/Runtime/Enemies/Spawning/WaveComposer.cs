using System.Collections.Generic;
using LastDescent.Core;

namespace LastDescent.Enemies
{
    /// <summary>
    /// Builds a random but budget-bounded enemy list for one wave. Repeatedly picks a weighted
    /// entry among those still affordable (cost ≤ remaining budget, under its per-wave cap) until
    /// nothing fits or the wave is full. Pure C#; deterministic for a seeded <see cref="System.Random"/>.
    /// </summary>
    public static class WaveComposer
    {
        /// <summary>Compose one wave.</summary>
        /// <param name="pool">Weighted entries.</param>
        /// <param name="budget">Total cost allowed.</param>
        /// <param name="maxCount">Max enemies (0 = unlimited, the budget still applies).</param>
        /// <param name="rng">Seeded random.</param>
        public static List<EnemyDefinition> Compose(IReadOnlyList<WaveEntry> pool, int budget, int maxCount, System.Random rng)
        {
            var result = new List<EnemyDefinition>();
            if (pool == null) return result;
            var counts = new Dictionary<WaveEntry, int>();
            var candidates = new List<WaveEntry>(pool.Count);
            int remaining = budget;

            while (maxCount <= 0 || result.Count < maxCount)
            {
                candidates.Clear();
                foreach (var e in pool)
                {
                    if (e == null || !e.Enemy || e.Weight <= 0f || e.EffectiveCost > remaining) continue;
                    if (e.MaxPerWave > 0 && counts.TryGetValue(e, out int c) && c >= e.MaxPerWave) continue;
                    candidates.Add(e);
                }
                if (candidates.Count == 0) break;

                var pick = WeightedRandom.Pick(candidates, x => x.Weight, rng);
                result.Add(pick.Enemy);
                remaining -= pick.EffectiveCost;
                counts[pick] = counts.TryGetValue(pick, out int n) ? n + 1 : 1;
            }
            return result;
        }

        /// <summary>Total budget cost of a composed wave (cost of the first matching entry per enemy).</summary>
        public static int CostOf(IReadOnlyList<EnemyDefinition> wave, IReadOnlyList<WaveEntry> pool)
        {
            int total = 0;
            foreach (var enemy in wave)
                foreach (var e in pool)
                    if (e != null && e.Enemy == enemy) { total += e.EffectiveCost; break; }
            return total;
        }
    }
}
