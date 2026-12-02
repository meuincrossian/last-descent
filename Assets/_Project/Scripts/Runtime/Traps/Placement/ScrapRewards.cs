using LastDescent.Core;

namespace LastDescent.Traps
{
    /// <summary>Server helper for whoever pays Scrap (corridor kills, chests): credits the Defender's wallet.</summary>
    public static class ScrapRewards
    {
        /// <summary>Server: give <paramref name="amount"/> scrap to the Defender. Returns false if there is none.</summary>
        public static bool ServerGrantToDefender(int amount)
        {
            if (amount <= 0) return false;
            var defender = PlayerRegistry.WithRole(PlayerRole.Defender);
            if (defender?.Wallet == null || !defender.Wallet.IsServer) return false;
            defender.Wallet.Add(Currency.Gold, amount); // HUD design: the Defender builds with gold
            return true;
        }
    }
}
