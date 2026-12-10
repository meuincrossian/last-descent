using LastDescent.Core;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>Healing potion. A player carries at most <see cref="PotionSlot.MaxCarried"/> (default <see cref="PotionRules.MaxCarried"/> = 2).</summary>
    [CreateAssetMenu(menuName = "LastDescent/Player/Potion", fileName = "Potion_")]
    public class PotionDefinition : ItemDefinition
    {
        [Tooltip("Fraction of max HP restored (0.5 = 50%).")]
        [SerializeField, Range(0.05f, 1f)] private float _healFraction = 0.5f;

        /// <summary>Fraction of max HP restored.</summary>
        public float HealFraction => _healFraction;
    }
}
