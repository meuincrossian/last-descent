using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>Pure rules for the potions a player may carry.</summary>
    public static class PotionRules
    {
        /// <summary>Default max potions on a player (design change: 2). <see cref="PotionSlot"/> serializes its own value.</summary>
        public const int MaxCarried = 2;

        /// <summary>True if a new potion can be added to a slot that currently holds <paramref name="carried"/>.</summary>
        public static bool CanAdd(int carried, int max = MaxCarried) => carried < Mathf.Max(0, max);

        /// <summary>True when <paramref name="carried"/> already reaches <paramref name="max"/> (shop shows "Full").</summary>
        public static bool IsFull(int carried, int max = MaxCarried) => !CanAdd(carried, max);

        /// <summary>True if drinking makes sense: holding one, alive and not at full HP.</summary>
        public static bool CanDrink(int carried, float currentHp, float maxHp) =>
            carried > 0 && currentHp > 0f && currentHp < maxHp;

        /// <summary>HP actually restored by a potion that heals <paramref name="fraction"/> of max HP.</summary>
        public static float HealAmount(float fraction, float currentHp, float maxHp) =>
            Mathf.Clamp(maxHp * Mathf.Clamp01(fraction), 0f, Mathf.Max(0f, maxHp - currentHp));
    }
}
