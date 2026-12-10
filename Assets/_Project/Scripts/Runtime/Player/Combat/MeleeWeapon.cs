using System.Collections.Generic;
using LastDescent.Core;
using LastDescent.FX;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>Melee swing: one overlap query, then every hostile target inside the arc takes a hit.</summary>
    public class MeleeWeapon : Weapon
    {
        /// <summary>Height of the swing centre above the feet.</summary>
        public const float SwingHeight = 0.5f;

        private static readonly Collider2D[] Hits = new Collider2D[32];
        private static readonly HashSet<IDamageable> AlreadyHit = new();

        private readonly MeleeWeaponDefinition _melee;

        /// <summary>Create from data.</summary>
        public MeleeWeapon(MeleeWeaponDefinition definition) : base(definition) => _melee = definition;

        /// <inheritdoc/>
        public override void ServerAttack(in AttackContext ctx)
        {
            Vector2 center = ctx.Origin + Vector2.up * SwingHeight;
            var filter = new ContactFilter2D { useLayerMask = true, layerMask = HittableMask, useTriggers = true };
            int count = Physics2D.OverlapCircle(center, _melee.Range, filter, Hits);
            AlreadyHit.Clear();
            for (int i = 0; i < count; i++)
            {
                var target = Hits[i].GetComponentInParent<IDamageable>();
                if (target == null || !target.IsAlive || target.Team == ctx.Team) continue;
                if (ctx.Attacker && target.transform == ctx.Attacker.transform) continue;
                Vector2 point = Hits[i].ClosestPoint(center);
                if (!MeleeArc.Contains(center, ctx.Direction, _melee.Range, _melee.ArcDegrees, point)) continue;
                if (!AlreadyHit.Add(target)) continue;
                Vector2 dir = (Vector2)target.transform.position - ctx.Origin;
                target.ApplyDamage(RollHit(ctx, dir.sqrMagnitude > 1e-4f ? dir : ctx.Direction));
            }
        }

        /// <inheritdoc/>
        public override void PlayFeedback(in AttackContext ctx, bool isServer)
        {
            // Pixel-art swing sized so its reach matches the hit range; the old slash prefab is the fallback.
            string id = _melee.ArcDegrees >= 200f ? PixelFxId.SpinSlash
                : _melee.ArcDegrees <= 90f ? PixelFxId.Thrust : PixelFxId.SwordSlash;
            if (FXEvents.PixelFxRadius(id, ctx.Origin, _melee.Range, ctx.Direction)) return;
            if (!_melee.SlashFx) return;
            float angle = Mathf.Atan2(ctx.Direction.y, ctx.Direction.x) * Mathf.Rad2Deg;
            Vector2 pos = ctx.Origin + Vector2.up * SwingHeight + ctx.Direction * (_melee.Range * 0.5f);
            var fx = PoolRegistry.Get(_melee.SlashFx, pos, Quaternion.Euler(0f, 0f, angle));
            if (fx) fx.transform.localScale = Vector3.one * _melee.Range;
        }

        /// <summary>Layers a melee swing can hit (enemies, hazards that take damage).</summary>
        public static int HittableMask => LayerMask.GetMask(Layers.Enemy, Layers.Hazard);
    }
}
