using System.Collections.Generic;
using LastDescent.Core;
using LastDescent.FX;
using PrimeTween;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>
    /// A thrown bomb. Non-networked and pooled: the server's copy deals the area damage; other machines
    /// play an identical cosmetic copy. Flies with PrimeTween (ground position + a hop on the visual child),
    /// then explodes and requests a camera shake.
    /// </summary>
    public class Grenade : MonoBehaviour, IPooled
    {
        private static readonly Collider2D[] Hits = new Collider2D[48];
        private static readonly HashSet<IDamageable> Done = new();

        [Tooltip("Child that hops (the sprite).")]
        [SerializeField] private Transform _visual;
        [SerializeField, Min(0f)] private float _hopHeight = 1.2f;
        [SerializeField] private GameObject _explosionFx;

        private GrenadeDefinition _def;
        private bool _authoritative;
        private Team _team;
        private ulong _sourceClientId;

        /// <inheritdoc/>
        public void OnTakenFromPool()
        {
            if (_visual) _visual.localPosition = Vector3.zero;
        }

        /// <summary>Throw from the current position to <paramref name="target"/>.</summary>
        public void Throw(GrenadeDefinition def, Vector2 target, bool authoritative, Team team, ulong sourceClientId)
        {
            _def = def;
            _authoritative = authoritative;
            _team = team;
            _sourceClientId = sourceClientId;
            Tween.Position(transform, target, def.FlightTime, Ease.Linear).OnComplete(this, g => g.Land(), warnIfTargetDestroyed: false);
            if (_visual) Tween.LocalPositionY(_visual, _hopHeight, def.FlightTime * 0.5f, Ease.OutQuad, 2, CycleMode.Yoyo);
        }

        // Sticky bomb: sit on the ground for the fuse, then go off. Everything else explodes on landing.
        private void Land()
        {
            if (_def.FuseSeconds > 0f)
                Tween.Delay(this, _def.FuseSeconds, g => g.Explode(), warnIfTargetDestroyed: false);
            else Explode();
        }

        private void Explode()
        {
            Vector2 center = transform.position;
            if (_authoritative)
            {
                var filter = new ContactFilter2D { useLayerMask = true, layerMask = MeleeWeapon.HittableMask, useTriggers = true };
                int n = Physics2D.OverlapCircle(center, _def.Radius, filter, Hits);
                Done.Clear();
                for (int i = 0; i < n; i++)
                {
                    var t = Hits[i].GetComponentInParent<IDamageable>();
                    if (t == null || !t.IsAlive || t.Team == _team || !Done.Add(t)) continue;
                    Vector2 dir = (Vector2)t.transform.position - center;
                    if (_def.Damage > 0f) t.ApplyDamage(new DamageInfo(_def.Damage, dir, _team, _def.Knockback, _sourceClientId));
                    if (_def.SlowFactor < 1f && t is Component c)
                    {
                        var status = c.GetComponent<StatusEffects>();
                        if (status) status.ApplySlow(_def.SlowFactor, _def.SlowSeconds);
                    }
                }
            }
            if (!FXEvents.PixelFxRadius(PixelFxId.SmallExplosion, center, _def.Radius) && _explosionFx)
            {
                var fx = PoolRegistry.Get(_explosionFx, center, Quaternion.identity);
                if (fx) fx.transform.localScale = Vector3.one * _def.Radius;
            }
            GameEvents.RaiseShake(center, _def.ShakeStrength);
            PoolRegistry.Release(gameObject);
        }

        private void OnDisable()
        {
            Tween.StopAll(this); // a pending sticky-bomb fuse
            Tween.StopAll(transform);
            if (_visual) Tween.StopAll(_visual);
        }
    }
}
