using System.Collections.Generic;
using UnityEngine;

namespace LastDescent.Core
{
    /// <summary>
    /// Every <see cref="ItemDefinition"/> in the game, so items can be sent over the
    /// network by id. One asset lives at Assets/_Project/Data/ItemDatabase.asset.
    /// </summary>
    [CreateAssetMenu(menuName = "LastDescent/Core/Item Database", fileName = "ItemDatabase")]
    public class ItemDatabase : ScriptableObject
    {
        [SerializeField] private List<ItemDefinition> _items = new();

        private Dictionary<string, ItemDefinition> _byId;

        /// <summary>All items.</summary>
        public IReadOnlyList<ItemDefinition> Items => _items;

        /// <summary>Find an item by <see cref="ItemDefinition.Id"/>; null if missing.</summary>
        public ItemDefinition Get(string id)
        {
            if (_byId == null || _byId.Count != _items.Count)
            {
                _byId = new Dictionary<string, ItemDefinition>();
                foreach (var item in _items)
                    if (item) _byId[item.Id] = item;
            }
            return id != null && _byId.TryGetValue(id, out var found) ? found : null;
        }

        /// <summary>All items of type <typeparamref name="T"/>.</summary>
        public IEnumerable<T> OfType<T>() where T : ItemDefinition
        {
            foreach (var item in _items)
                if (item is T t) yield return t;
        }

        /// <summary>Editor/builder use: register an item if it is not already listed.</summary>
        public void Register(ItemDefinition item)
        {
            if (item && !_items.Contains(item)) { _items.Add(item); _byId = null; }
        }
    }
}
