using LastDescent.Core;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>Small heart: heals a fraction of max HP. Stays on the floor while HP is full.</summary>
    public class HealPickup : Pickup
    {
        [SerializeField, Range(0.01f, 1f)] private float _healFraction = 0.15f;

        /// <inheritdoc/>
        protected override bool CanBeCollectedBy(IPlayerAvatar player) =>
            base.CanBeCollectedBy(player) && player.Health.Current < player.Health.Max;

        /// <inheritdoc/>
        protected override bool TryApply(IPlayerAvatar player)
        {
            var h = player.Health;
            if (h.Current >= h.Max) return false;
            h.Heal(h.Max * _healFraction);
            return true;
        }
    }
}
