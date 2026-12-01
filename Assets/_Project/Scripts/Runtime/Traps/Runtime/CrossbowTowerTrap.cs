using LastDescent.Core;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Traps
{
    /// <summary>
    /// Tháp nỏ — stone tower with a swivelling crossbow. The server scans for the nearest visible enemy
    /// (Physics2D overlap + line-of-sight raycast), leads its aim and fires; each shot is replayed on every
    /// machine as a pooled bolt (the server's bolt deals the damage). The tower is solid and carves the navmesh.
    /// Stats: Damage per bolt, Cooldown = seconds between shots, Range, Speed = bolt speed.
    /// </summary>
    public class CrossbowTowerTrap : Trap
    {
        [SerializeField] private Transform _head;
        [SerializeField] private SpriteRenderer _headRenderer;
        [Tooltip("Non-networked bolt prefab with CrossbowBolt (pooled).")]
        [SerializeField] private GameObject _boltPrefab;
        [SerializeField, Min(1f)] private float _turnSpeed = 540f;
        [SerializeField, Min(0.02f)] private float _scanInterval = 0.2f;
        [Tooltip("Aim at the body, not the feet.")]
        [SerializeField] private Vector2 _aimOffset = new(0f, 0.45f);
        [Tooltip("Fire once the head is within this many degrees of the aim.")]
        [SerializeField, Min(0f)] private float _fireTolerance = 8f;
        [SerializeField, Min(0f)] private float _muzzleDistance = 0.45f;

        private readonly NetworkVariable<float> _aimAngle = new();
        private readonly Collider2D[] _scan = new Collider2D[24];
        private Health _target;
        private float _nextScan, _nextShot, _angle, _recoil;
        private Vector3 _headBase;

        protected override void Awake()
        {
            base.Awake();
            if (_head) _headBase = _head.localPosition;
        }

        private Vector2 Muzzle => _head ? (Vector2)_head.position : (Vector2)transform.position;

        private void FixedUpdate()
        {
            if (!IsServer || !IsSpawned) return;
            var s = Stats;
            if (Time.time >= _nextScan || (_target && !_target.IsAlive))
            {
                _nextScan = Time.time + _scanInterval;
                _target = FindTarget(s.Range);
            }
            if (!_target) return;

            Vector2 aimAt = (Vector2)_target.transform.position + _aimOffset;
            var body = _target.GetComponent<Rigidbody2D>();
            if (body) aimAt = LeadAim.InterceptPoint(Muzzle, aimAt, body.linearVelocity, s.Speed);
            Vector2 dir = aimAt - Muzzle;
            float want = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            _angle = Mathf.MoveTowardsAngle(_angle, want, _turnSpeed * Time.fixedDeltaTime);
            if (Mathf.Abs(Mathf.DeltaAngle(_aimAngle.Value, _angle)) > 0.5f) _aimAngle.Value = _angle;

            if (Time.time >= _nextShot && Mathf.Abs(Mathf.DeltaAngle(_angle, want)) < _fireTolerance)
            {
                _nextShot = Time.time + Mathf.Max(0.05f, s.Cooldown);
                Vector2 fireDir = new(Mathf.Cos(_angle * Mathf.Deg2Rad), Mathf.Sin(_angle * Mathf.Deg2Rad));
                FireRpc(Muzzle + fireDir * _muzzleDistance, fireDir, s.Speed, s.Range + 1f, s.Damage);
            }
        }

        private Health FindTarget(float range)
        {
            Health best = null;
            float bestD = float.MaxValue;
            Vector2 from = Muzzle;
            var filter = new ContactFilter2D { useTriggers = true };
            filter.SetLayerMask(Layers.Enemies);
            int n = Physics2D.OverlapCircle(from, range, filter, _scan);
            for (int i = 0; i < n; i++)
            {
                var h = EnemyFrom(_scan[i]);
                if (!h) continue;
                Vector2 to = (Vector2)h.transform.position + _aimOffset;
                float d = (to - from).sqrMagnitude;
                if (d >= bestD) continue;
                if (Physics2D.Linecast(from, to, Layers.ProjectileBlockers)) continue; // wall in the way
                bestD = d;
                best = h;
            }
            return best;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void FireRpc(Vector2 origin, Vector2 direction, float speed, float range, float damage)
        {
            _recoil = 1f;
            if (!_boltPrefab) return;
            var go = PoolRegistry.Get(_boltPrefab, origin, Quaternion.identity);
            var bolt = go ? go.GetComponent<CrossbowBolt>() : null;
            if (bolt) bolt.Launch(direction, speed, range, damage, 0f, BuilderClientId, IsServer);
        }

        private void Update()
        {
            if (!_head) return;
            float target = IsServer ? _angle : _aimAngle.Value;
            float z = IsServer ? target : Mathf.MoveTowardsAngle(_head.eulerAngles.z, target, _turnSpeed * Time.deltaTime);
            _head.rotation = Quaternion.Euler(0f, 0f, z);
            if (_headRenderer) _headRenderer.flipY = Mathf.Abs(Mathf.DeltaAngle(z, 0f)) > 90f;
            _recoil = Mathf.MoveTowards(_recoil, 0f, Time.deltaTime * 1.2f);
            _head.localPosition = _headBase - _head.parent.InverseTransformDirection(_head.right) * (_recoil * 0.12f);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.5f);
            Gizmos.DrawWireSphere(Muzzle, Definition ? Definition.Stats(1).Range : 6f);
        }
    }
}
