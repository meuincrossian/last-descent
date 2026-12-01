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
        [Tooltip("Stays on the pedestal after a purchase (potions). Buying still fails if the player already carries one.")]
        public bool Restocks;
        [Tooltip("0 = use the item's own price.")]
        [Min(0)] public int PriceOverride;

        /// <summary>Gold price.</summary>
        public int Price => PriceOverride > 0 ? PriceOverride : (Item ? Item.Price : 0);
        /// <summary>Roll weight.</summary>
        public float Weight => Item ? Item.RollWeight : 0f;
    }

    /// <summary>The trader's stock table; a few entries are rolled each run.</summary>
    [CreateAssetMenu(menuName = "LastDescent/Flow/Shop Pool", fileName = "ShopPool")]
    public class ShopPool : ScriptableObject
    {
        [SerializeField] private List<ShopEntry> _entries = new();

        /// <summary>All entries.</summary>
        public IReadOnlyList<ShopEntry> Entries => _entries;

        /// <summary>Roll <paramref name="count"/> distinct entries; one restocking entry (potion) is guaranteed if any.</summary>
        public List<ShopEntry> Roll(int count, int seed) =>
            StockRoller.Roll(_entries.FindAll(e => e != null && e.Item), e => e.Weight, count, seed, e => e.Restocks);

        /// <summary>Entry by item id, or null.</summary>
        public ShopEntry Find(string itemId) => _entries.Find(e => e != null && e.Item && e.Item.Id == itemId);

        /// <summary>Builder use: replace the contents.</summary>
        public void EditorSet(IEnumerable<ShopEntry> entries) => _entries = new List<ShopEntry>(entries);
    }
}
