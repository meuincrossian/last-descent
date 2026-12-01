using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastDescent.Enemies
{
    /// <summary>One line of a drop table: what may drop, how likely, how many.</summary>
    [Serializable]
    public class LootEntry
    {
        [Tooltip("What this line is meant to drop (documentation while the prefab is still empty).")]
        public string Label;
        [Tooltip("Pickup prefab (gold coin, energy orb, potion…). Should carry a NetworkObject so clients see it.")]
        public GameObject PickupPrefab;
        [Tooltip("Chance 0..1 that this line drops at all.")]
        [Range(0f, 1f)] public float Chance = 0.5f;
        [Min(0)] public int MinCount = 1;
        [Min(0)] public int MaxCount = 1;
    }

    /// <summary>Result of a loot roll: a prefab and how many to spawn.</summary>
    public readonly struct LootDrop
    {
        /// <summary>Prefab to spawn.</summary>
        public readonly GameObject Prefab;
        /// <summary>How many copies.</summary>
        public readonly int Count;

        /// <summary>Create a drop.</summary>
        public LootDrop(GameObject prefab, int count) { Prefab = prefab; Count = count; }
    }

    /// <summary>Pure loot rolling (seeded <see cref="System.Random"/>, unit-testable).</summary>
    public static class LootTable
    {
        /// <summary>
        /// Roll every entry independently. Entries without a prefab (not wired yet) are skipped
        /// without consuming randomness so results stay stable when prefabs get assigned later.
        /// </summary>
        public static List<LootDrop> Roll(IReadOnlyList<LootEntry> entries, System.Random rng)
        {
            var drops = new List<LootDrop>();
            if (entries == null) return drops;
            foreach (var e in entries)
            {
                if (e == null || !e.PickupPrefab) continue;
                if (rng.NextDouble() >= e.Chance) continue;
                int min = Math.Max(0, Math.Min(e.MinCount, e.MaxCount));
                int max = Math.Max(e.MinCount, e.MaxCount);
                int count = rng.Next(min, max + 1);
                if (count > 0) drops.Add(new LootDrop(e.PickupPrefab, count));
            }
            return drops;
        }
    }
}
