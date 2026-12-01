using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>Pure rules for the single potion a player may carry.</summary>
    public static class PotionRules
    {
        /// <summary>Max potions on a player (GDD: always exactly one).</summary>
        public const int MaxCarried = 1;

        /// <summary>True if a new potion can be added to a slot that currently holds <paramref name="carried"/>.</summary>
        public static bool CanAdd(int carried) => carried < MaxCarried;

        /// <summary>True if drinking makes sense: holding one, alive and not at full HP.</summary>
        public static bool CanDrink(int carried, float currentHp, float maxHp) =>
            carried > 0 && currentHp > 0f && currentHp < maxHp;

        /// <summary>HP actually restored by a potion that heals <paramref name="fraction"/> of max HP.</summary>
        public static float HealAmount(float fraction, float currentHp, float maxHp) =>
            Mathf.Clamp(maxHp * Mathf.Clamp01(fraction), 0f, Mathf.Max(0f, maxHp - currentHp));
    }
}
