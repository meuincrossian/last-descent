using LastDescent.Core;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>Everything an attack needs to know about who attacks and where.</summary>
    public struct AttackContext
    {
        /// <summary>Attacker's pivot (feet) in world space.</summary>
        public Vector2 Origin;
        /// <summary>Normalised aim direction.</summary>
        public Vector2 Direction;
        /// <summary>Seed shared by server and clients so spread looks the same everywhere.</summary>
        public int Seed;
        /// <summary>Attacker team.</summary>
        public Team Team;
        /// <summary>NGO client id of the attacker's owner.</summary>
        public ulong SourceClientId;
        /// <summary>The attacking player object (for ignoring self).</summary>
        public GameObject Attacker;
    }

    /// <summary>
    /// Runtime weapon built from a <see cref="WeaponDefinition"/>. Holds the fire-rate state and performs attacks.
    /// <see cref="ServerAttack"/> runs on the server only and deals damage;
    /// <see cref="PlayFeedback"/> runs on every machine for visuals.
    /// </summary>
    public abstract class Weapon
    {
        /// <summary>Server accepts shots up to this fraction of the interval early (network jitter).</summary>
        public const float ServerTolerance = 0.15f;

        private readonly FireCooldown _localCooldown;
        private readonly FireCooldown _serverCooldown;

        /// <summary>The data.</summary>
        public WeaponDefinition Definition { get; }
        /// <summary>Damage multiplier from Trader upgrades (1 = not upgraded). Set by <see cref="WeaponHolder"/>.</summary>
        public float DamageMultiplier { get; set; } = 1f;

        /// <summary>Create the runtime weapon.</summary>
        protected Weapon(WeaponDefinition definition)
        {
            Definition = definition;
            _localCooldown = new FireCooldown(definition.FireRate);
            _serverCooldown = new FireCooldown(definition.FireRate, ServerTolerance);
        }

        /// <summary>Owner-side gate so we don't spam the server with requests.</summary>
        public bool LocalIsReady(double now, int energy) =>
            _localCooldown.IsReady(now) && EnergyRules.CanAfford(energy, Definition.EnergyCost);

        /// <summary>Owner-side: mark a request as sent.</summary>
        public void LocalMarkFired(double now) => _localCooldown.TryFire(now);

        /// <summary>Server-side validation: fire rate and energy. Consumes the cooldown when it passes.</summary>
        public bool ServerTryConsume(double now, int energy)
        {
            if (!EnergyRules.CanAfford(energy, Definition.EnergyCost)) return false;
            return _serverCooldown.TryFire(now);
        }

        /// <summary>Roll damage for one hit.</summary>
        protected DamageInfo RollHit(in AttackContext ctx, Vector2 direction)
        {
            var roll = DamageCalculator.Roll(Definition.Damage * DamageMultiplier, Definition.CritChance, Definition.CritMultiplier, Random.value);
            return new DamageInfo(roll.Amount, direction, ctx.Team, Definition.Knockback, ctx.SourceClientId, roll.IsCritical);
        }

        /// <summary>Server: perform the attack (damage, authoritative projectiles).</summary>
        public abstract void ServerAttack(in AttackContext ctx);

        /// <summary>Every machine: visuals for the attack. <paramref name="isServer"/> is true on the host/server.</summary>
        public abstract void PlayFeedback(in AttackContext ctx, bool isServer);
    }
}
