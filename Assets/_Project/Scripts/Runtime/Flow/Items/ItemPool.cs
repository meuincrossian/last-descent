using System.Collections.Generic;
using LastDescent.Core;
using UnityEngine;

namespace LastDescent.Flow
{
    /// <summary>A list of items to roll from (role chests, lobby rack).</summary>
    [CreateAssetMenu(menuName = "LastDescent/Flow/Item Pool", fileName = "ItemPool")]
    public class ItemPool : ScriptableObject
    {
        [SerializeField] private List<ItemDefinition> _items = new();
        [Tooltip("How many distinct items one roll gives.")]
        [SerializeField, Min(0)] private int _rollCount = 2;

        /// <summary>All items.</summary>
        public IReadOnlyList<ItemDefinition> Items => _items;
        /// <summary>Items per roll.</summary>
        public int RollCount => _rollCount;

        /// <summary>Roll <see cref="RollCount"/> distinct items by <see cref="ItemDefinition.RollWeight"/>.</summary>
        public List<ItemDefinition> Roll(int seed) =>
            StockRoller.Roll(_items.FindAll(i => i), i => i.RollWeight, _rollCount, seed);

        /// <summary>Find by id (clients resolve synced ids with this).</summary>
        public ItemDefinition Find(string id) => _items.Find(i => i && i.Id == id);

        /// <summary>Builder use: replace the contents.</summary>
        public void EditorSet(IEnumerable<ItemDefinition> items, int rollCount)
        {
            _items = new List<ItemDefinition>(items);
            _rollCount = rollCount;
        }
    }
}
