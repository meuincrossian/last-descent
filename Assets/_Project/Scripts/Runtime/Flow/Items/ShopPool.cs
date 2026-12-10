using System;
using System.Collections.Generic;
using LastDescent.Core;
using UnityEngine;

namespace LastDescent.Flow
{
    /// <summary>One thing the trader may sell.</summary>
    [Serializable]
    public class ShopEntry
    {
        /// <summary>The item.</summary>
        public ItemDefinition Item;
        [Tooltip("Stays on the pedestal after a purchase (potions). Buying still fails if the player's potion slot is full.")]
        public bool Restocks;
        [Tooltip("0 = use the item's own price.")]
        [Min(0)] public int PriceOverride;

        /// <summary>List price in gold, before the pool's <see cref="ShopPool.PriceMultiplier"/> (use <see cref="ShopPool.PriceOf"/> to charge).</summary>
        public int Price => PriceOverride > 0 ? PriceOverride : (Item ? Item.Price : 0);
        /// <summary>Attack / Potion / Support (decides which roles may buy it).</summary>
        public ShopCategory Category => ShopRules.CategoryOf(Item);
        /// <summary>Roll weight.</summary>
        public float Weight => Item ? Item.RollWeight : 0f;
    }

    /// <summary>The trader's stock table; a few entries are rolled each run.</summary>
    [CreateAssetMenu(menuName = "LastDescent/Flow/Shop Pool", fileName = "ShopPool")]
    public class ShopPool : ScriptableObject
    {
        [SerializeField] private List<ShopEntry> _entries = new();
        [Tooltip("Every price is multiplied by this and rounded (0.7 = 30% cheaper). Shown and charged the same.")]
        [SerializeField, Range(0.1f, 2f)] private float _priceMultiplier = ShopRules.DefaultPriceMultiplier;
        [Tooltip("Attack items (guns, swords, grenades) guaranteed in each roll, so both roles always find weapons.")]
        [SerializeField, Min(0)] private int _minAttackItems = 2;
        [Tooltip("Support items (traps, armor: Defender only) guaranteed in each roll.")]
        [SerializeField, Min(0)] private int _minSupportItems = 1;

        /// <summary>All entries.</summary>
        public IReadOnlyList<ShopEntry> Entries => _entries;
        /// <summary>Global price multiplier (0.7 = 30% cheaper).</summary>
        public float PriceMultiplier => _priceMultiplier;

        /// <summary>Gold actually shown and charged for <paramref name="entry"/> (list price × multiplier, rounded).</summary>
        public int PriceOf(ShopEntry entry) => entry == null ? 0 : ShopRules.Discounted(entry.Price, _priceMultiplier);

        /// <summary>
        /// Roll <paramref name="count"/> distinct entries: one restocking entry (potion) first if any, then at least
        /// the configured number of attack and support items (when the pool has them), then weighted random picks.
        /// Same seed + same pool = same result.
        /// </summary>
        public List<ShopEntry> Roll(int count, int seed)
        {
            var result = new List<ShopEntry>(Math.Max(0, count));
            var remaining = _entries.FindAll(e => e != null && e.Item);
            if (count <= 0 || remaining.Count == 0) return result;

            Take(result, remaining, e => e.Restocks, 1, count, seed, true);
            Take(result, remaining, e => !e.Restocks && e.Category == ShopCategory.Attack, _minAttackItems, count, seed + 1, true);
            Take(result, remaining, e => !e.Restocks && e.Category == ShopCategory.Support, _minSupportItems, count, seed + 2, true);
            Take(result, remaining, e => !e.Restocks, count, count, seed + 3, false);
            return result;
        }

        // Move up to `wanted` weighted picks matching `filter` from `remaining` into `result`, never past `count`.
        // Guaranteed picks treat a zero weight as tiny so they still happen.
        private static void Take(List<ShopEntry> result, List<ShopEntry> remaining, Predicate<ShopEntry> filter,
            int wanted, int count, int seed, bool guaranteed)
        {
            int n = Math.Min(wanted, count - result.Count);
            if (n <= 0) return;
            Func<ShopEntry, float> weight = guaranteed ? (Func<ShopEntry, float>)(e => Math.Max(0.0001f, e.Weight)) : e => e.Weight;
            var picks = StockRoller.Roll(remaining.FindAll(filter), weight, n, seed);
            foreach (var pick in picks) { result.Add(pick); remaining.Remove(pick); }
        }

        /// <summary>Entry by item id, or null.</summary>
        public ShopEntry Find(string itemId) => _entries.Find(e => e != null && e.Item && e.Item.Id == itemId);

        /// <summary>Builder use: replace the contents.</summary>
        public void EditorSet(IEnumerable<ShopEntry> entries) => _entries = new List<ShopEntry>(entries);
    }
}
