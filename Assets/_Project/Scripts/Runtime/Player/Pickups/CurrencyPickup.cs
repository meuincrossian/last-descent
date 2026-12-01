using LastDescent.Core;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>Gold or Scrap. Gold goes to the recipient (the killer) if one is set, otherwise whoever touches it.</summary>
    public class CurrencyPickup : Pickup
    {
        [SerializeField] private Currency _currency = Currency.Gold;
        [SerializeField, Min(1)] private int _amount = 5;

        /// <summary>Which currency.</summary>
        public Currency Currency => _currency;
        /// <summary>Amount granted.</summary>
        public int Amount => _amount;

        /// <summary>Server, before or after Spawn: set the amount.</summary>
        public void ServerSetAmount(int amount) => _amount = Mathf.Max(1, amount);

        /// <inheritdoc/>
        protected override bool CanBeCollectedBy(IPlayerAvatar player)
        {
            if (!base.CanBeCollectedBy(player)) return false;
            // Scrap is the Defender's resource once roles exist.
            return _currency != Currency.Scrap || player.Role != PlayerRole.Attacker;
        }

        /// <inheritdoc/>
        protected override bool TryApply(IPlayerAvatar player)
        {
            if (!player.Wallet) return false;
            player.Wallet.Add(_currency, _amount);
            return true;
        }
    }
}
