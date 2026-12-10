using LastDescent.Core;
using LastDescent.FX;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>Launch parameters for one projectile.</summary>
    public struct ProjectileLaunch
    {
        /// <summary>Start position.</summary>
        public Vector2 Position;
        /// <summary>Normalised direction.</summary>
        public Vector2 Direction;
        /// <summary>Units per second.</summary>
        public float Speed;
        /// <summary>Max travel distance before it fizzles.</summary>
        public float MaxDistance;
        /// <summary>The hit to apply (server copy only).</summary>
        public DamageInfo Hit;
        /// <summary>Area radius applied on impact (0 = single target).</summary>
        public float SplashRadius;
        /// <summary>True for the server's copy, which deals damage. Client copies are cosmetic.</summary>
        public bool Authoritative;
    }

    /// <summary>
    /// A bullet, pellet, arrow or cannonball. Non-networked and pooled through <see cref="PoolRegistry"/>.
    /// Network model: the server spawns the authoritative copy (it alone applies damage on
    /// <see cref="OnTriggerEnter2D"/>); every other machine spawns an identical cosmetic copy from the same
    /// seed via an RPC. Both copies stop on walls (<see cref="Layers.ProjectileBlockers"/>) and on hostile bodies.
    /// Needs a Rigidbody2D (Dynamic, gravity 0, continuous) and a trigger collider on layer PlayerProjectile.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class Projectile : MonoBehaviour, IPooled
    {
        private static readonly Collider2D[] SplashHits = new Collider2D[32];

        [Tooltip("Pooled FX spawned where the projectile stops (optional).")]
        [SerializeField] private GameObject _impactFx;
        [Tooltip("Pooled FX for splash impacts (optional, falls back to impact FX).")]
        [SerializeField] private GameObject _splashFx;

        private Rigidbody2D _body;
        private ProjectileLaunch _launch;
        private Vector2 _start;
        private bool _done;

        private void Awake() => _body = GetComponent<Rigidbody2D>();

        /// <inheritdoc/>
        public void OnTakenFromPool() => _done = false;

        /// <summary>Start flying.</summary>
        public void Launch(in ProjectileLaunch launch)
        {
            _launch = launch;
            _start = launch.Position;
            _done = false;
            transform.SetPositionAndRotation(launch.Position,
                Quaternion.Euler(0f, 0f, Mathf.Atan2(launch.Direction.y, launch.Direction.x) * Mathf.Rad2Deg));
            _body.position = launch.Position;
            _body.linearVelocity = launch.Direction * launch.Speed;
        }

        private void FixedUpdate()
        {
            if (_done) return;
            if ((_body.position - _start).sqrMagnitude >= _launch.MaxDistance * _launch.MaxDistance) Stop(false);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_done) return;
            if (((1 << other.gameObject.layer) & Layers.ProjectileBlockers) != 0) { Stop(true); return; }

            var target = other.GetComponentInParent<IDamageable>();
            if (target == null || !target.IsAlive || target.Team == _launch.Hit.SourceTeam) return;
            if (_launch.Authoritative && _launch.SplashRadius <= 0f) target.ApplyDamage(_launch.Hit);
            Stop(true);
        }

        private void Stop(bool impact)
        {
            _done = true;
            _body.linearVelocity = Vector2.zero;
            if (impact)
            {
                bool splash = _launch.SplashRadius > 0f;
                if (splash) Splash();
                // Pixel-art impact (explosion sized to the splash radius); the old prefabs are the fallback.
                bool played = splash
                    ? FXEvents.PixelFxRadius(PixelFxId.SmallExplosion, transform.position, _launch.SplashRadius)
                    : FXEvents.PixelFx(PixelFxId.BulletImpact, transform.position, _launch.Direction, 0.8f);
                var fx = splash && _splashFx ? _splashFx : _impactFx;
                if (!played && fx) PoolRegistry.Get(fx, transform.position, Quaternion.identity);
            }
            PoolRegistry.Release(gameObject);
        }

        private void Splash()
        {
            if (_launch.Authoritative)
            {
                var filter = new ContactFilter2D { useLayerMask = true, layerMask = MeleeWeapon.HittableMask, useTriggers = true };
                int n = Physics2D.OverlapCircle(transform.position, _launch.SplashRadius, filter, SplashHits);
                var hit = _launch.Hit;
                for (int i = 0; i < n; i++)
                {
                    var t = SplashHits[i].GetComponentInParent<IDamageable>();
                    if (t == null || !t.IsAlive || t.Team == hit.SourceTeam) continue;
                    // Each target once: Health ignores repeats only via i-frames, so dedupe by first collider.
                    if (FirstColliderIndexOf(t, i) != i) continue;
                    var dir = (Vector2)t.transform.position - (Vector2)transform.position;
                    t.ApplyDamage(new DamageInfo(hit.Amount, dir, hit.SourceTeam, hit.Knockback, hit.SourceClientId, hit.IsCritical));
                }
            }
            GameEvents.RaiseShake(transform.position, 0.35f);
        }

        private static int FirstColliderIndexOf(IDamageable target, int upTo)
        {
            for (int j = 0; j <= upTo; j++)
                if (SplashHits[j].GetComponentInParent<IDamageable>() == target) return j;
            return upTo;
        }
    }
}
