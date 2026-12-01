using LastDescent.Core;
using UnityEngine;

namespace LastDescent.Traps
{
    /// <summary>The Defender's build bar: traps in slot order 1..6, the scrap rules and the cursor art.</summary>
    [CreateAssetMenu(menuName = "LastDescent/Traps/Trap Loadout", fileName = "TrapLoadout")]
    public class TrapLoadout : ScriptableObject
    {
        [SerializeField] private TrapDefinition[] _slots = new TrapDefinition[6];
        [SerializeField] private ScrapRules _rules;
        [Tooltip("Cell cursor of the placement ghost (place_cursor.png).")]
        [SerializeField] private Sprite _cursorSprite;

        /// <summary>Number of slots.</summary>
        public int Count => _slots?.Length ?? 0;
        /// <summary>Scrap economy.</summary>
        public ScrapRules Rules => _rules;
        /// <summary>Ghost cursor sprite.</summary>
        public Sprite CursorSprite => _cursorSprite;

        /// <summary>Trap in 0-based slot <paramref name="index"/>, or null.</summary>
        public TrapDefinition Get(int index) => index >= 0 && index < Count ? _slots[index] : null;

        /// <summary>0-based slot of <paramref name="definition"/>, or -1.</summary>
        public int IndexOf(TrapDefinition definition)
        {
            for (int i = 0; i < Count; i++) if (_slots[i] == definition) return i;
            return -1;
        }
    }
}
