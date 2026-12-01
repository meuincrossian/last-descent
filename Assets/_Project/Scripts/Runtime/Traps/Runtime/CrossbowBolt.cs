using LastDescent.Core;
using UnityEngine;

namespace LastDescent.Traps
{
    /// <summary>
    /// Pooled crossbow bolt. Every machine flies its own copy for the visuals; only the server copy
    /// (<c>authoritative</c>) deals damage. Hurts the first enemy it touches, stops at walls/cover/doors.
    /// </summary>
    public class CrossbowBolt : MonoBehaviour, IPooled
    {
        [SerializeField, Min(0.01f)] private float _radius = 0.15f;

        private Vector2 _dir;
        private float _speed, _damage, _life, _knockback;
        private ulong _sourceClientId;
        private bool _authoritative;
        private readonly RaycastHit2D[] _hits = new RaycastHit2D[8];

        /// <summary>Start flying.</summary>
        public void Launch(Vector2 direction, float speed, float range, float damage, float knockback, ulong sourceClientId, bool authoritative)
        {
            _dir = direction.sqrMagnitude > 0f ? direction.normalized : Vector2.right;
            _speed = Mathf.Max(0.1f, speed);
            _life = range / _speed;
            _damage = damage;
            _knockback = knockback;
            _sourceClientId = sourceClientId;
            _authoritative = authoritative;
            transform.rotation = Quaternion.FromToRotation(Vector3.right, _dir);
        }

        /// <inheritdoc/>
        public void OnTakenFromPool() => _life = 0f;

        private void Update()
        {
            if (_life <= 0f) { PoolRegistry.Release(gameObject); return; }
            float step = _speed * Time.deltaTime;
            Vector2 p = transform.position;

            var wall = Physics2D.Raycast(p, _dir, step, Layers.ProjectileBlockers);
            float maxDist = wall ? wall.distance : step;
            var filter = new ContactFilter2D { useTriggers = true };
            filter.SetLayerMask(Layers.Enemies);
            int n = Physics2D.CircleCast(p, _radius, _dir, filter, _hits, maxDist);
            for (int i = 0; i < n; i++)
            {
                var h = _hits[i].collider.GetComponentInParent<Health>();
                if (!h || !h.IsAlive || h.Team != Team.Enemy) continue;
                if (_authoritative)
                    h.ApplyDamage(new DamageInfo(_damage, _dir, Team.Player, _knockback, _sourceClientId));
                PoolRegistry.Release(gameObject);
                return;
            }
            if (wall) { PoolRegistry.Release(gameObject); return; }

            transform.position = p + _dir * step;
            _life -= Time.deltaTime;
        }
    }
}
