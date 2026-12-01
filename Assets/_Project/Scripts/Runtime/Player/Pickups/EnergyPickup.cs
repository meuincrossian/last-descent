using LastDescent.Core;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>Blue energy orb dropped by enemies: refills gun energy.</summary>
    public class EnergyPickup : Pickup
    {
        [SerializeField, Min(1)] private int _amount = 15;

        /// <inheritdoc/>
        protected override bool CanBeCollectedBy(IPlayerAvatar player)
        {
            var holder = player?.gameObject.GetComponent<WeaponHolder>();
            return base.CanBeCollectedBy(player) && holder && holder.NeedsEnergy;
        }

        /// <inheritdoc/>
        protected override bool TryApply(IPlayerAvatar player)
        {
            var holder = player.gameObject.GetComponent<WeaponHolder>();
            if (!holder || !holder.NeedsEnergy) return false;
            holder.ServerAddEnergy(_amount);
            return true;
        }
    }
}
