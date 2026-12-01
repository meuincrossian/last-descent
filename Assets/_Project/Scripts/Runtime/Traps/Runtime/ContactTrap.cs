using System.Collections.Generic;
using LastDescent.Core;
using UnityEngine;

namespace LastDescent.Traps
{
    /// <summary>
    /// A trap that acts on enemies touching its trigger colliders (layer Trap). Colliders on the trap
    /// root report directly; colliders on moving children report through <see cref="TrapTriggerRelay"/>.
    /// The server keeps the list of enemies inside and runs <see cref="ServerTick"/> every physics step.
    /// </summary>
    public abstract class ContactTrap : Trap
    {
        private readonly Dictionary<Health, int> _contacts = new();
        private readonly List<Health> _occupants = new();
        private readonly List<Health> _gone = new();
        private readonly List<Health> _snapshot = new();

        /// <summary>
        /// Living enemies touching the trap this step (server only). A snapshot, so hits that kill
        /// (and fire exit callbacks) never modify the list being iterated.
        /// </summary>
        protected IReadOnlyList<Health> Occupants => _snapshot;

        private void OnTriggerEnter2D(Collider2D other) => HandleTriggerEnter(other);
        private void OnTriggerExit2D(Collider2D other) => HandleTriggerExit(other);

        /// <summary>A hitbox started touching <paramref name="other"/>.</summary>
        public void HandleTriggerEnter(Collider2D other)
        {
            if (!IsServer || !IsSpawned) return;
            var h = EnemyFrom(other);
            if (!h) return;
            _contacts.TryGetValue(h, out int n);
            _contacts[h] = n + 1;
            if (n == 0) { _occupants.Add(h); OnEnemyEntered(h); }
        }

        /// <summary>A hitbox stopped touching <paramref name="other"/>.</summary>
        public void HandleTriggerExit(Collider2D other)
        {
            if (!IsServer || !other) return;
            var h = other.GetComponentInParent<Health>();
            if (!h || !_contacts.TryGetValue(h, out int n)) return;
            if (n > 1) { _contacts[h] = n - 1; return; }
            Remove(h);
        }

        private void FixedUpdate()
        {
            PhysicsStep(Time.fixedDeltaTime);
            if (!IsServer || !IsSpawned) return;
            _gone.Clear();
            foreach (var h in _occupants) if (!h || !h.IsAlive) _gone.Add(h);
            foreach (var h in _gone) Remove(h);
            PruneHitTimers();
            _snapshot.Clear();
            _snapshot.AddRange(_occupants);
            ServerTick(Time.fixedDeltaTime);
        }

        private void Remove(Health h)
        {
            _contacts.Remove(h);
            if (_occupants.Remove(h)) OnEnemyExited(h);
        }

        /// <summary>Every physics step on every machine (move kinematic hitboxes here).</summary>
        protected virtual void PhysicsStep(float dt) { }

        /// <summary>Server, every physics step, after the occupant list is cleaned.</summary>
        protected abstract void ServerTick(float dt);

        /// <summary>Server: an enemy started touching the trap.</summary>
        protected virtual void OnEnemyEntered(Health enemy) { }

        /// <summary>Server: an enemy stopped touching the trap or died.</summary>
        protected virtual void OnEnemyExited(Health enemy) { }
    }
}
