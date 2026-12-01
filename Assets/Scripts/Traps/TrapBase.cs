using System.Collections.Generic;
using UnityEngine;

namespace AncientDungeon.Traps
{
    /// <summary>
    /// Shared helpers for player-placed traps. Traps find their victims with overlap queries
    /// (no trigger callbacks), so they work regardless of the physics layer matrix.
    /// </summary>
    public abstract class TrapBase : MonoBehaviour
    {
        [Tooltip("Shown in the placement bar.")]
        public string displayName = "Trap";

        readonly Dictionary<Health, float> _nextHit = new();
        static readonly Collider2D[] Buffer = new Collider2D[32];
        static ContactFilter2D _filter;
        static bool _filterReady;

        static ContactFilter2D Filter
        {
            get
            {
                if (!_filterReady) { _filter = new ContactFilter2D { useTriggers = true }; _filter.NoFilter(); _filterReady = true; }
                return _filter;
            }
        }

        /// <summary>Damages one target if its per-target cooldown has elapsed. Returns true on a hit.</summary>
        protected bool Hit(Health h, float damage, float cooldown)
        {
            if (!h || h.IsDead) return false;
            if (_nextHit.TryGetValue(h, out var t) && Time.time < t) return false;
            _nextHit[h] = Time.time + cooldown;
            h.TakeDamage(damage);
            return true;
        }

        protected static int OverlapCircle(Vector2 centre, float radius, List<Health> results)
        {
            results.Clear();
            int n = Physics2D.OverlapCircle(centre, radius, Filter, Buffer);
            Collect(n, results);
            return results.Count;
        }

        protected static int OverlapBox(Vector2 centre, Vector2 size, List<Health> results)
        {
            results.Clear();
            int n = Physics2D.OverlapBox(centre, size, 0f, Filter, Buffer);
            Collect(n, results);
            return results.Count;
        }

        static void Collect(int n, List<Health> results)
        {
            for (int i = 0; i < n; i++)
            {
                var h = Buffer[i].GetComponentInParent<Health>();
                if (h && !h.IsDead && !results.Contains(h)) results.Add(h);
            }
        }

        protected static Health Nearest(Vector2 from, float range)
        {
            Health best = null;
            float bestD = range * range;
            foreach (var h in Health.All)
            {
                if (!h || h.IsDead) continue;
                float d = ((Vector2)h.transform.position - from).sqrMagnitude;
                if (d < bestD) { bestD = d; best = h; }
            }
            return best;
        }
    }
}
