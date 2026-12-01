using UnityEngine;

namespace AncientDungeon.Traps
{
    /// <summary>Stone pedestal with a swivelling crossbow that shoots bolts at the nearest enemy in range.</summary>
    public class CrossbowTower : TrapBase
    {
        public Transform head;
        public SpriteRenderer headRenderer;
        public Sprite boltSprite;
        public float range = 6f;
        public float fireInterval = 1.1f;
        public float turnSpeed = 540f;
        public float boltSpeed = 13f;
        public float damage = 10f;

        float _nextShot, _recoil;
        Vector3 _headBase;

        void Start() => _headBase = head.localPosition;

        void Update()
        {
            var target = Nearest(head.position, range);
            _recoil = Mathf.MoveTowards(_recoil, 0f, Time.deltaTime * 1.2f);
            if (!target) { head.localPosition = _headBase; return; }

            // lead the target a little
            Vector2 aimAt = (Vector2)target.transform.position + new Vector2(0f, 0.45f);
            var rb = target.GetComponent<Rigidbody2D>();
            if (rb) aimAt += rb.linearVelocity * (Vector2.Distance(head.position, aimAt) / boltSpeed);
            Vector2 dir = aimAt - (Vector2)head.position;
            float want = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            float z = Mathf.MoveTowardsAngle(head.eulerAngles.z, want, turnSpeed * Time.deltaTime);
            head.rotation = Quaternion.Euler(0f, 0f, z);
            headRenderer.flipY = Mathf.Abs(Mathf.DeltaAngle(z, 0f)) > 90f;
            head.localPosition = _headBase - head.right * (_recoil * 0.12f);

            if (Time.time >= _nextShot && Mathf.Abs(Mathf.DeltaAngle(z, want)) < 8f)
            {
                _nextShot = Time.time + fireInterval;
                _recoil = 1f;
                CrossbowBolt.Fire(boltSprite, head.position + head.right * 0.45f, head.right, boltSpeed, damage, range + 1f);
            }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.5f);
            Gizmos.DrawWireSphere(head ? head.position : transform.position, range);
        }
    }
}
