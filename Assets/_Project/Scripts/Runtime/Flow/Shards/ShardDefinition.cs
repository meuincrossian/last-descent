using LastDescent.Core;
using UnityEngine;

namespace LastDescent.Flow
{
    /// <summary>One of the four Ancient Seal shards (Ember, Arcane, Crimson, Abyss).</summary>
    [CreateAssetMenu(menuName = "LastDescent/Flow/Shard Definition", fileName = "Shard")]
    public class ShardDefinition : ScriptableObject
    {
        [SerializeField, Range(0, 3)] private int _index;
        [SerializeField] private string _displayName = "Shard";
        [SerializeField] private Color _color = Color.white;
        [SerializeField] private Sprite _sprite;

        /// <summary>0..3, also the bit in the team inventory.</summary>
        public int Index => _index;
        /// <summary>e.g. "Shard I: Ember".</summary>
        public string DisplayName => _displayName;
        /// <summary>Glow / light colour.</summary>
        public Color Color => _color;
        /// <summary>World and HUD sprite.</summary>
        public Sprite Sprite => _sprite;
        /// <summary>Who may pick it up (None = anyone).</summary>
        public PlayerRole Collector => ShardRules.RequiredRole(_index);

        /// <summary>Builder use.</summary>
        public void EditorSet(int index, string displayName, Color color, Sprite sprite)
        {
            _index = index; _displayName = displayName; _color = color; _sprite = sprite;
        }
    }
}
