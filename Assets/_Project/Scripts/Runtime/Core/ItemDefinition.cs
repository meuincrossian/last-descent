using UnityEngine;

namespace LastDescent.Core
{
    /// <summary>Rarity tier, used for random rolls and FX colour.</summary>
    public enum Rarity : byte { Common, Rare, Epic, Legendary }

    /// <summary>
    /// Base data for anything a player can buy, find in a chest or pick up
    /// (weapons, traps, potions). Concrete systems derive from this.
    /// </summary>
    public abstract class ItemDefinition : ScriptableObject
    {
        [SerializeField] private string _id;
        [SerializeField] private string _displayName;
        [SerializeField, TextArea] private string _description;
        [SerializeField] private Sprite _icon;
        [SerializeField, Min(0)] private int _price = 10;
        [SerializeField] private Rarity _rarity = Rarity.Common;
        [Tooltip("Relative weight in random rolls (chests, trader stock, drops).")]
        [SerializeField, Min(0f)] private float _rollWeight = 1f;

        /// <summary>Stable id used over the network and in item tables.</summary>
        public string Id => string.IsNullOrEmpty(_id) ? name : _id;
        /// <summary>Name shown to players.</summary>
        public string DisplayName => string.IsNullOrEmpty(_displayName) ? name : _displayName;
        /// <summary>Short description.</summary>
        public string Description => _description;
        /// <summary>Icon for UI.</summary>
        public Sprite Icon => _icon;
        /// <summary>Gold price at the trader.</summary>
        public int Price => _price;
        /// <summary>Rarity tier.</summary>
        public Rarity Rarity => _rarity;
        /// <summary>Weight for random rolls.</summary>
        public float RollWeight => _rollWeight;
    }
}
