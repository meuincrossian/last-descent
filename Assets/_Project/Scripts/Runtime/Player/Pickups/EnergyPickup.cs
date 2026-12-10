using System;
using LastDescent.Core;
using LastDescent.FX;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>
    /// "Energy": the blue diamond dropped by enemies. Flies to the nearest living player like gold does (the magnet
    /// no longer waits for the gun to be below its cap) and refills that player's gun energy
    /// (<see cref="WeaponHolder.ServerAddEnergy"/>, clamped to the cap). Other resources (e.g. a Defender mana pool)
    /// can hook <see cref="Collected"/>.
    /// </summary>
    public class EnergyPickup : Pickup
    {
        /// <summary>Name shown to players for this pickup.</summary>
        public const string DisplayName = "Energy";

        [SerializeField, Min(1)] private int _amount = 15;

        /// <summary>Energy granted on pickup.</summary>
        public int Amount => _amount;

        /// <summary>
        /// Server only: raised after an energy pickup is collected. Args: the collector and <see cref="Amount"/>.
        /// Hook point for other energy-like resources (e.g. Defender mana); gun energy is already added when it fires.
        /// </summary>
        public static event Action<IPlayerAvatar, int> Collected;

        /// <inheritdoc/>
        protected override bool TryApply(IPlayerAvatar player)
        {
            var holder = player.gameObject.GetComponent<WeaponHolder>();
            if (holder) holder.ServerAddEnergy(_amount);
            Collected?.Invoke(player, _amount);
            return true;
        }

        /// <inheritdoc/>
        protected override void OnCollectedFeedback() =>
            FXEvents.FloatText((Vector2)transform.position + Vector2.up * 0.6f, $"+{_amount} {DisplayName}", new Color(0.45f, 0.8f, 1f));
    }
}
