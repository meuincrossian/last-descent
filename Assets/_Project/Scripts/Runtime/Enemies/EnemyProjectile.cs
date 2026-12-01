using LastDescent.Core;
using UnityEngine;

namespace LastDescent.Enemies
{
    /// <summary>
    /// Arrow / bolt fired by ranged enemies. Not networked: the server's copy is authoritative
    /// (deals damage), client copies are cosmetic. Pooled through <see cref="PoolRegistry"/>.
    /// Layer EnemyProjectile, trigger collider, stops on <see cref="Layers.ProjectileBlockers"/>.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public class EnemyProjectile : MonoBehaviour, IPooled
    {
        private Rigidbody2D _body;
        private float _damage;
        private float _knockback;
        private bool _authoritative;
        private float _expireAt;
        private bool _done;

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _body.gravityScale = 0f;
            GetComponent<Collider2D>().isTrigger = true;
        }

        /// <inheritdoc/>
        public void OnTakenFromPool() => _done = false;

        /// <summary>Fly along <paramref name="direction"/>. Only an authoritative copy deals damage.</summary>
        public void Launch(Vector2 direction, float speed, float damage, float knockback, float lifetime, bool authoritative)
        {
            direction = direction.sqrMagnitude > 0f ? direction.normalized : Vector2.right;
            _damage = damage;
            _knockback = knockback;
            _authoritative = authoritative;
            _expireAt = Time.time + lifetime;
            _done = false;
            transform.right = direction;
            if (!_body) _body = GetComponent<Rigidbody2D>();
            _body.linearVelocity = direction * speed;
        }

        private void Update()
        {
            if (!_done && Time.time >= _expireAt) Finish();
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_done) return;
            if ((Layers.ProjectileBlockers & (1 << other.gameObject.layer)) != 0) { Finish(); return; }

            var target = other.GetComponentInParent<IDamageable>();
            if (target == null || target.Team != Team.Player || !target.IsAlive) return;
            if (_authoritative)
                target.ApplyDamage(new DamageInfo(_damage, _body.linearVelocity, Team.Enemy, _knockback));
            Finish();
        }

        private void Finish()
        {
            _done = true;
            if (_body) _body.linearVelocity = Vector2.zero;
            PoolRegistry.Release(gameObject);
        }
    }
}
