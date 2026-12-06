using System.Collections.Generic;
using LastDescent.Core;
using LastDescent.FX;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>Ranged weapon: spawns one projectile per pellet along a deterministic spread.</summary>
    public class GunWeapon : Weapon
    {
        private static readonly List<Vector2> Directions = new();
        private readonly GunWeaponDefinition _gun;

        /// <summary>Create from data.</summary>
        public GunWeapon(GunWeaponDefinition definition) : base(definition) => _gun = definition;

        /// <inheritdoc/>
        public override void ServerAttack(in AttackContext ctx) => Spawn(ctx, true);

        /// <inheritdoc/>
        public override void PlayFeedback(in AttackContext ctx, bool isServer)
        {
            // The host already shows its authoritative copies; other machines spawn cosmetic twins.
            if (!isServer) Spawn(ctx, false);
            FXEvents.PixelFx(_gun.Pellets > 1 ? PixelFxId.MuzzleShotgun : PixelFxId.MuzzlePistol, ctx.Origin, ctx.Direction);
            if (_gun.ShakeOnAttack > 0f) GameEvents.RaiseShake(ctx.Origin, _gun.ShakeOnAttack);
        }

        private void Spawn(in AttackContext ctx, bool authoritative)
        {
            if (!_gun.ProjectilePrefab) return;
            ShotPattern.Directions(ctx.Direction, _gun.Pellets, _gun.SpreadDegrees, _gun.JitterDegrees, ctx.Seed, Directions);
            Vector2 muzzle = ctx.Origin + _gun.MuzzleOffset;
            foreach (var dir in Directions)
            {
                var p = PoolRegistry.Get(_gun.ProjectilePrefab, muzzle, Quaternion.identity);
                if (!p) continue;
                p.Launch(new ProjectileLaunch
                {
                    Position = muzzle,
                    Direction = dir,
                    Speed = _gun.ProjectileSpeed,
                    MaxDistance = _gun.Range,
                    Hit = authoritative ? RollHit(ctx, dir) : new DamageInfo(0f, dir, ctx.Team),
                    SplashRadius = _gun.SplashRadius,
                    Authoritative = authoritative,
                });
            }
        }
    }
}
