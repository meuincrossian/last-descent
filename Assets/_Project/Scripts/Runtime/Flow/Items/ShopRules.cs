using System;
using LastDescent.Core;
using LastDescent.Player;

namespace LastDescent.Flow
{
    /// <summary>What kind of thing a shop entry is, for the role rule.</summary>
    public enum ShopCategory : byte
    {
        /// <summary>Guns, swords, grenades: both roles may buy.</summary>
        Attack = 0,
        /// <summary>Health potions: both roles may buy (carry limit still applies).</summary>
        Potion = 1,
        /// <summary>Traps, armor and other defense gear: Defender only.</summary>
        Support = 2,
    }

    /// <summary>Pure trader rules: categories, who may buy what, and discounted prices.</summary>
    public static class ShopRules
    {
        /// <summary>Default trader price multiplier (30% cheaper than the item's list price).</summary>
        public const float DefaultPriceMultiplier = 0.7f;

        /// <summary>Category of <paramref name="item"/>: weapons and grenades are Attack, potions Potion, the rest Support.</summary>
        public static ShopCategory CategoryOf(ItemDefinition item) => item switch
        {
            WeaponDefinition => ShopCategory.Attack,
            GrenadeDefinition => ShopCategory.Attack,
            PotionDefinition => ShopCategory.Potion,
            _ => ShopCategory.Support,
        };

        /// <summary>
        /// May <paramref name="role"/> buy something of <paramref name="category"/>? Attack items and potions: everyone.
        /// Support items: only the Defender.
        /// </summary>
        public static bool CanBuy(ShopCategory category, PlayerRole role) =>
            category != ShopCategory.Support || role == PlayerRole.Defender;

        /// <summary>
        /// Trader price: <paramref name="basePrice"/> × <paramref name="multiplier"/>, rounded half-up to a whole gold
        /// amount. A non-free item never becomes free (minimum 1). Negative inputs count as 0.
        /// </summary>
        public static int Discounted(int basePrice, float multiplier)
        {
            if (basePrice <= 0) return 0;
            double scaled = basePrice * (double)Math.Max(0f, multiplier);
            int price = (int)Math.Floor(scaled + 0.5 + 1e-4); // epsilon: 25 × 0.7f must give 18, not 17
            return Math.Max(1, price);
        }
    }
}
