using LastDescent.Core;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Boss
{
    /// <summary>
    /// Guardian bolt (layer EnemyProjectile). The server owns the real one: a Dynamic Rigidbody2D with a trigger
    /// collider that damages players and dies on walls. Clients get the start position in the spawn message and the
    /// velocity through a NetworkVariable, then simulate it locally (no NetworkTransform traffic).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public class BossProjectile : NetworkBehaviour
    {
        private readonly NetworkVariable<Vector2> _velocity = new();

        private Rigidbody2D _body;
        private float _damage;
        private float _dieAt;
        private bool _done;

        private void Awake() => _body = GetComponent<Rigidbody2D>();

        /// <summary>Server, before Spawn: set flight values.</summary>
        public void Init(Vector2 velocity, float damage, float lifetime)
        {
            _velocity.Value = velocity;
            _damage = damage;
            _dieAt = Time.time + lifetime;
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg);
        }

        /// <inheritdoc/>
        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            // Every machine: the rock breaks where it stopped.
            LastDescent.FX.FXEvents.PixelFx(LastDescent.FX.PixelFxId.BluntHit, transform.position, default, 0.7f);
            base.OnNetworkDespawn();
        }

        public override void OnNetworkSpawn()
        {
            _done = false;
            if (IsServer) _body.linearVelocity = _velocity.Value;
            else _body.simulated = false;
        }

        private void Update()
        {
            if (!IsSpawned) return;
            if (!IsServer)
            {
                transform.position += (Vector3)(_velocity.Value * Time.deltaTime);
                return;
            }
            if (Time.time >= _dieAt) Finish();
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!IsServer || _done || !IsSpawned) return;
            var target = other.GetComponentInParent<IDamageable>();
            if (target != null && target.Team != Team.Enemy && !other.isTrigger)
            {
                if (target.IsAlive) target.ApplyDamage(new DamageInfo(_damage, _velocity.Value, Team.Enemy, 2f));
                Finish();
                return;
            }
            if (target == null && !other.isTrigger && ((1 << other.gameObject.layer) & Layers.ProjectileBlockers) != 0) Finish();
        }

        private void Finish()
        {
            if (_done) return;
            _done = true;
            _body.linearVelocity = Vector2.zero;
            NetworkObject.Despawn(true);
        }
    }
}
