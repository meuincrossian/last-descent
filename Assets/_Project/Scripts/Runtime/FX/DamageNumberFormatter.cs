using System.Globalization;
using UnityEngine;

namespace LastDescent.FX
{
    /// <summary>Pure text/size rules for floating damage numbers.</summary>
    public static class DamageNumberFormatter
    {
        /// <summary>
        /// Text for an amount: rounded to a whole number (at least 1 for any positive amount),
        /// "+N" for heals, "N!" for crits. Returns an empty string for zero/negative amounts.
        /// </summary>
        public static string Format(float amount, DamageNumberKind kind)
        {
            if (amount <= 0f || float.IsNaN(amount)) return string.Empty;
            int value = Mathf.Max(1, Mathf.RoundToInt(amount));
            string n = value.ToString(CultureInfo.InvariantCulture);
            return kind switch
            {
                DamageNumberKind.Heal => "+" + n,
                DamageNumberKind.Critical => n + "!",
                _ => n,
            };
        }

        /// <summary>Scale multiplier: crits are bigger by <paramref name="critScale"/>.</summary>
        public static float Scale(DamageNumberKind kind, float critScale) =>
            kind == DamageNumberKind.Critical ? Mathf.Max(1f, critScale) : 1f;
    }
}
