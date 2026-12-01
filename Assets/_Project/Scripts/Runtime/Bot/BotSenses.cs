using System.Collections.Generic;
using LastDescent.Core;
using UnityEngine;

namespace LastDescent.Bot
{
    /// <summary>
    /// Looks at the world for the bot using only Core contracts and physics queries:
    /// partner (PlayerRegistry), enemies / boss / pylons (Health on the Enemy layer), chests (IInteractable),
    /// the active BuildZone, spawn pillars (SpawnerRegistry) and incoming enemy projectiles.
    /// </summary>
    public class BotSenses
    {
        private const int MaxCorridorId = 8;

        private readonly GameObject _self;
        private readonly BotSettings _s;
        private readonly List<Collider2D> _hits = new(32);
        private readonly HashSet<Health> _seen = new();

        /// <summary>The other player, or null.</summary>
        public IPlayerAvatar Partner { get; private set; }
        /// <summary>Nearest living enemy (not a pylon), or null.</summary>
        public Health NearestEnemy { get; private set; }
        /// <summary>Distance to <see cref="NearestEnemy"/> (float.MaxValue if none).</summary>
        public float NearestEnemyDistance { get; private set; }
        /// <summary>The enemy with the most max HP nearby (boss phase only), or null.</summary>
        public Health Boss { get; private set; }
        /// <summary>Nearest living armor pylon (enemy Health that is also an IEnemySpawner), or null.</summary>
        public Health NearestPylon { get; private set; }
        /// <summary>Nearest interactable the bot may use, or null.</summary>
        public Component Interactable { get; private set; }
        /// <summary>The active trap zone, or null.</summary>
        public BuildZone ActiveZone { get; private set; }
        /// <summary>Closest enemy projectile flying toward the bot, or null.</summary>
        public Rigidbody2D IncomingProjectile { get; private set; }
        /// <summary>Nearest running spawn pillar, or null.</summary>
        public Transform RunningSpawner { get; private set; }

        /// <summary>Create for the bot object.</summary>
        public BotSenses(GameObject self, BotSettings settings)
        {
            _self = self;
            _s = settings;
        }

        /// <summary>Refresh everything. <paramref name="self"/> is the bot's own avatar (may be null).</summary>
        public void Refresh(IPlayerAvatar self, RoundPhase phase, ICollection<Component> ignoredInteractables)
        {
            Vector2 pos = _self.transform.position;
            Partner = FindPartner(self);
            ScanEnemies(pos, phase == RoundPhase.Round4Boss);
            Interactable = FindInteractable(pos, ignoredInteractables);
            ActiveZone = FindActiveZone();
            IncomingProjectile = FindIncomingProjectile(pos);
            RunningSpawner = FindRunningSpawner(pos);
        }

        /// <summary>World rect of a zone's collider.</summary>
        public static Rect ZoneRect(BuildZone zone)
        {
            if (!zone || !zone.TryGetComponent(out BoxCollider2D box)) return default;
            var b = box.bounds;
            return new Rect(b.min, b.size);
        }

        private IPlayerAvatar FindPartner(IPlayerAvatar self)
        {
            foreach (var p in PlayerRegistry.All)
            {
                if (p == null || p == self || !p.gameObject || p.gameObject == _self) continue;
                return p;
            }
            return null;
        }

        private void ScanEnemies(Vector2 pos, bool bossPhase)
        {
            NearestEnemy = null; Boss = null; NearestPylon = null;
            NearestEnemyDistance = float.MaxValue;
            float pylonD = float.MaxValue, bossMax = 0f;
            _seen.Clear();

            Overlap(pos, Mathf.Max(_s.SearchRadius, _s.AggroRadius), Layers.Enemies);
            foreach (var c in _hits)
            {
                var h = c.GetComponentInParent<Health>();
                if (!h || !h.IsAlive || h.Team != Team.Enemy || !_seen.Add(h)) continue;
                float d = Vector2.Distance(pos, h.transform.position);
                bool isPylon = h.GetComponent<IEnemySpawner>() != null;
                if (isPylon)
                {
                    if (d < pylonD) { pylonD = d; NearestPylon = h; }
                    continue;
                }
                if (d < NearestEnemyDistance) { NearestEnemyDistance = d; NearestEnemy = h; }
                if (bossPhase && h.Max > bossMax) { bossMax = h.Max; Boss = h; }
            }
        }

        private Component FindInteractable(Vector2 pos, ICollection<Component> ignored)
        {
            Component best = null; float bestD = float.MaxValue;
            Overlap(pos, _s.SearchRadius * 0.5f, ~0);
            foreach (var c in _hits)
            {
                var it = c.GetComponentInParent<IInteractable>();
                if (it is not Component comp || (ignored != null && ignored.Contains(comp))) continue;
                if (!it.CanInteract(_self)) continue;
                float d = Vector2.Distance(pos, comp.transform.position);
                if (d < bestD) { bestD = d; best = comp; }
            }
            return best;
        }

        private static BuildZone FindActiveZone()
        {
            for (int id = 0; id <= MaxCorridorId; id++)
            {
                var z = BuildZone.ForCorridor(id);
                if (z && z.IsActive) return z;
            }
            return null;
        }

        private Rigidbody2D FindIncomingProjectile(Vector2 pos)
        {
            Rigidbody2D best = null; float bestD = float.MaxValue;
            Overlap(pos, _s.DodgeRadius, LayerMask.GetMask(Layers.EnemyProjectile));
            foreach (var c in _hits)
            {
                var rb = c.attachedRigidbody;
                if (!rb) continue;
                Vector2 toMe = pos - rb.position;
                if (Vector2.Dot(rb.linearVelocity, toMe) <= 0f) continue; // flying away
                float d = toMe.sqrMagnitude;
                if (d < bestD) { bestD = d; best = rb; }
            }
            return best;
        }

        private static Transform FindRunningSpawner(Vector2 pos)
        {
            Transform best = null; float bestD = float.MaxValue;
            foreach (var s in SpawnerRegistry.All)
            {
                if (s is not Component c || !c || !s.IsRunning) continue;
                float d = ((Vector2)c.transform.position - pos).sqrMagnitude;
                if (d < bestD) { bestD = d; best = c.transform; }
            }
            return best;
        }

        private void Overlap(Vector2 pos, float radius, int mask)
        {
            _hits.Clear();
            var filter = new ContactFilter2D { useLayerMask = true, layerMask = mask, useTriggers = true };
            Physics2D.OverlapCircle(pos, radius, filter, _hits);
        }
    }
}
