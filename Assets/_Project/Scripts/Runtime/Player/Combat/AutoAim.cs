using System.Collections.Generic;
using LastDescent.Core;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>
    /// Soul Knight style auto-aim: the target is the nearest living <see cref="Team.Enemy"/>
    /// <see cref="IDamageable"/> in range with line of sight (raycast against <see cref="Layers.ProjectileBlockers"/>).
    /// Without a target the aim falls back to the movement / facing direction.
    /// Runs on the driver machine only (owner human or server bot).
    /// </summary>
    [RequireComponent(typeof(PlayerAvatar))]
    public class AutoAim : MonoBehaviour
    {
        [Tooltip("Used when no weapon is held.")]
        [SerializeField, Min(1f)] private float _defaultRange = 8f;
        [SerializeField, Min(0.02f)] private float _refreshInterval = 0.1f;
        [Tooltip("Height of the eyes / target centre above the feet for line-of-sight tests.")]
        [SerializeField] private float _eyeHeight = 0.5f;

        private static readonly Collider2D[] Hits = new Collider2D[64];
        private readonly List<AimCandidate> _candidates = new();
        private readonly List<Transform> _targets = new();

        private PlayerAvatar _avatar;
        private PlayerMotor _motor;
        private WeaponHolder _holder;
        private float _nextRefresh;
        private Transform _target;

        /// <summary>Current target (null = none).</summary>
        public Transform Target => _target;
        /// <summary>Normalised aim direction (target, else movement, else facing).</summary>
        public Vector2 Direction { get; private set; } = Vector2.down;
        /// <summary>Search radius for the active weapon.</summary>
        public float Range => _holder && _holder.ActiveDefinition ? _holder.ActiveDefinition.AutoAimRange : _defaultRange;

        private void Awake()
        {
            _avatar = GetComponent<PlayerAvatar>();
            _motor = GetComponent<PlayerMotor>();
            _holder = GetComponent<WeaponHolder>();
        }

        private void Update()
        {
            if (!_avatar.IsDriver) return;
            if (Time.time >= _nextRefresh)
            {
                _nextRefresh = Time.time + _refreshInterval;
                _target = FindTarget();
            }
            if (_target && (!_target.gameObject.activeInHierarchy || !IsAlive(_target))) _target = null;

            Vector2 origin = Eye;
            Vector2? targetPos = _target ? (Vector2)_target.position + Vector2.up * _eyeHeight : null;
            Vector2 move = _avatar.Intent != null ? _avatar.Intent.Move : Vector2.zero;
            Vector2 facing = _motor ? _motor.LastMoveDirection : Direction;
            Direction = AutoAimSelector.AimDirection(origin, targetPos, move, facing);
        }

        private Vector2 Eye => (Vector2)transform.position + Vector2.up * _eyeHeight;

        private Transform FindTarget()
        {
            Vector2 origin = Eye;
            float range = Range;
            var filter = new ContactFilter2D { useLayerMask = true, layerMask = Layers.Enemies, useTriggers = true };
            int n = Physics2D.OverlapCircle(origin, range, filter, Hits);
            _candidates.Clear();
            _targets.Clear();
            for (int i = 0; i < n; i++)
            {
                var d = Hits[i].GetComponentInParent<IDamageable>();
                if (d == null || _targets.Contains(d.transform)) continue;
                _targets.Add(d.transform);
                int priority = Hits[i].GetComponentInParent<IAimPriority>()?.AimPriority ?? 0;
                _candidates.Add(new AimCandidate((Vector2)d.transform.position + Vector2.up * _eyeHeight, d.IsAlive, d.Team == Team.Enemy, priority));
            }
            int best = AutoAimSelector.SelectTarget(origin, _candidates, range, HasLineOfSight);
            return best >= 0 ? _targets[best] : null;
        }

        /// <summary>True if nothing in <see cref="Layers.ProjectileBlockers"/> lies between the points.</summary>
        public static bool HasLineOfSight(Vector2 from, Vector2 to)
        {
            Vector2 d = to - from;
            return !Physics2D.Raycast(from, d.normalized, d.magnitude, Layers.ProjectileBlockers);
        }

        private static bool IsAlive(Transform t)
        {
            var d = t.GetComponent<IDamageable>();
            return d != null && d.IsAlive;
        }
    }
}
