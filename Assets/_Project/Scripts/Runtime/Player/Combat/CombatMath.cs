using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>Result of one damage roll.</summary>
    public readonly struct DamageRoll
    {
        /// <summary>Final damage.</summary>
        public readonly float Amount;
        /// <summary>True if the roll was a critical hit.</summary>
        public readonly bool IsCritical;

        /// <summary>Create a roll.</summary>
        public DamageRoll(float amount, bool isCritical) { Amount = amount; IsCritical = isCritical; }
    }

    /// <summary>Pure damage formulas (no Unity state, unit tested).</summary>
    public static class DamageCalculator
    {
        /// <summary>
        /// Roll damage. <paramref name="roll01"/> is a uniform random value in [0,1);
        /// the hit is critical when it is below <paramref name="critChance"/>.
        /// </summary>
        public static DamageRoll Roll(float baseDamage, float critChance, float critMultiplier, float roll01)
        {
            float dmg = Mathf.Max(0f, baseDamage);
            bool crit = roll01 < Mathf.Clamp01(critChance);
            return new DamageRoll(crit ? dmg * Mathf.Max(1f, critMultiplier) : dmg, crit);
        }
    }

    /// <summary>
    /// Fire-rate gate. Tracks when the next attack is allowed.
    /// <c>tolerance</c> lets the server accept shots that arrive slightly early because of network jitter.
    /// </summary>
    public sealed class FireCooldown
    {
        private double _nextReady = double.MinValue;

        /// <summary>Attacks per second.</summary>
        public float FireRate { get; }
        /// <summary>Fraction of the interval that may be skipped (0..0.5).</summary>
        public float Tolerance { get; }
        /// <summary>Seconds between attacks.</summary>
        public float Interval => IntervalFor(FireRate);

        /// <summary>Create a cooldown for <paramref name="fireRate"/> attacks per second.</summary>
        public FireCooldown(float fireRate, float tolerance = 0f)
        {
            FireRate = Mathf.Max(0.01f, fireRate);
            Tolerance = Mathf.Clamp(tolerance, 0f, 0.5f);
        }

        /// <summary>Seconds between attacks for a given rate.</summary>
        public static float IntervalFor(float fireRate) => 1f / Mathf.Max(0.01f, fireRate);

        /// <summary>True if an attack is allowed at <paramref name="now"/>.</summary>
        public bool IsReady(double now) => now >= _nextReady - Interval * Tolerance;

        /// <summary>Consume an attack if ready. Returns false (and changes nothing) otherwise.</summary>
        public bool TryFire(double now)
        {
            if (!IsReady(now)) return false;
            _nextReady = now + Interval;
            return true;
        }

        /// <summary>Forget the last shot.</summary>
        public void Reset() => _nextReady = double.MinValue;
    }

    /// <summary>Pure energy rules for guns.</summary>
    public static class EnergyRules
    {
        /// <summary>True if <paramref name="energy"/> pays for <paramref name="cost"/>.</summary>
        public static bool CanAfford(int energy, int cost) => cost <= 0 || energy >= cost;

        /// <summary>Energy after paying <paramref name="cost"/> (unchanged if not affordable).</summary>
        public static int Spend(int energy, int cost) => CanAfford(energy, cost) ? energy - Mathf.Max(0, cost) : energy;

        /// <summary>Energy after adding <paramref name="amount"/>, clamped to [0, max].</summary>
        public static int Add(int energy, int amount, int max) => Mathf.Clamp(energy + amount, 0, Mathf.Max(0, max));

        /// <summary>How many shots <paramref name="energy"/> pays for (int.MaxValue for free weapons).</summary>
        public static int ShotsLeft(int energy, int cost) => cost <= 0 ? int.MaxValue : Mathf.Max(0, energy) / cost;

        /// <summary>
        /// Passive regeneration. Adds <paramref name="perSecond"/> × <paramref name="dt"/> to the fractional
        /// <paramref name="carry"/> and moves whole points into <paramref name="whole"/>. Returns the new carry.
        /// </summary>
        public static float Regen(float carry, float perSecond, float dt, out int whole)
        {
            whole = 0;
            if (perSecond <= 0f || dt <= 0f) return carry;
            carry += perSecond * dt;
            whole = Mathf.FloorToInt(carry);
            return carry - whole;
        }
    }

    /// <summary>Deterministic pellet directions so the server and every client draw the same spread.</summary>
    public static class ShotPattern
    {
        /// <summary>
        /// Fill <paramref name="result"/> with <paramref name="pellets"/> directions around <paramref name="aim"/>.
        /// Pellets are spaced evenly over <paramref name="spreadDegrees"/>, then jittered by
        /// <paramref name="jitterDegrees"/> using <paramref name="seed"/>.
        /// </summary>
        public static void Directions(Vector2 aim, int pellets, float spreadDegrees, float jitterDegrees, int seed, List<Vector2> result)
        {
            result.Clear();
            if (aim.sqrMagnitude < 1e-6f) aim = Vector2.right;
            aim.Normalize();
            pellets = Mathf.Max(1, pellets);
            var rng = new System.Random(seed);
            float baseAngle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
            for (int i = 0; i < pellets; i++)
            {
                float t = pellets == 1 ? 0.5f : i / (float)(pellets - 1);
                float offset = (t - 0.5f) * spreadDegrees;
                float jitter = ((float)rng.NextDouble() * 2f - 1f) * jitterDegrees;
                float a = (baseAngle + offset + jitter) * Mathf.Deg2Rad;
                result.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)));
            }
        }
    }

    /// <summary>One possible auto-aim target, as plain data.</summary>
    public readonly struct AimCandidate
    {
        /// <summary>World position.</summary>
        public readonly Vector2 Position;
        /// <summary>Is it alive.</summary>
        public readonly bool IsAlive;
        /// <summary>Is it hostile to the shooter.</summary>
        public readonly bool IsHostile;
        /// <summary>Higher wins over nearer: boss-fight objectives (pylons, the boss) beat minions.</summary>
        public readonly int Priority;

        /// <summary>Create a candidate.</summary>
        public AimCandidate(Vector2 position, bool isAlive, bool isHostile, int priority = 0)
        {
            Position = position; IsAlive = isAlive; IsHostile = isHostile; Priority = priority;
        }
    }

    /// <summary>Pure auto-aim target selection (Soul Knight style: nearest visible enemy in range).</summary>
    public static class AutoAimSelector
    {
        /// <summary>
        /// Index of the living hostile candidate within <paramref name="range"/> that passes
        /// <paramref name="hasLineOfSight"/> (may be null = always visible): highest <see cref="AimCandidate.Priority"/>
        /// first, nearest among equals. Returns -1 if none.
        /// </summary>
        public static int SelectTarget(Vector2 origin, IReadOnlyList<AimCandidate> candidates, float range,
            Func<Vector2, Vector2, bool> hasLineOfSight)
        {
            int best = -1;
            int bestPriority = int.MinValue;
            float bestSq = float.MaxValue;
            float rangeSq = range * range;
            for (int i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                if (!c.IsAlive || !c.IsHostile) continue;
                float sq = (c.Position - origin).sqrMagnitude;
                if (sq > rangeSq) continue;
                if (c.Priority < bestPriority || (c.Priority == bestPriority && sq >= bestSq)) continue;
                if (hasLineOfSight != null && !hasLineOfSight(origin, c.Position)) continue;
                best = i;
                bestPriority = c.Priority;
                bestSq = sq;
            }
            return best;
        }

        /// <summary>
        /// Aim direction: toward the target if any, else the movement direction, else the last facing.
        /// Always normalised (falls back to right).
        /// </summary>
        public static Vector2 AimDirection(Vector2 origin, Vector2? target, Vector2 move, Vector2 lastFacing)
        {
            if (target.HasValue && (target.Value - origin).sqrMagnitude > 1e-6f) return (target.Value - origin).normalized;
            if (move.sqrMagnitude > 0.01f) return move.normalized;
            if (lastFacing.sqrMagnitude > 1e-6f) return lastFacing.normalized;
            return Vector2.right;
        }
    }

    /// <summary>Pure melee arc test.</summary>
    public static class MeleeArc
    {
        /// <summary>True if <paramref name="point"/> lies within <paramref name="radius"/> and inside the arc.</summary>
        public static bool Contains(Vector2 origin, Vector2 aim, float radius, float arcDegrees, Vector2 point)
        {
            Vector2 to = point - origin;
            if (to.sqrMagnitude > radius * radius) return false;
            if (to.sqrMagnitude < 1e-4f || arcDegrees >= 360f) return true;
            return Vector2.Angle(aim, to) <= arcDegrees * 0.5f;
        }
    }
}
