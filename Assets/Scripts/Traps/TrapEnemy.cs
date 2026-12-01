using UnityEngine;

namespace AncientDungeon.Traps
{
    /// <summary>
    /// Test enemy for the trap scene: walks along a list of points, animates from a horizontal
    /// sprite sheet, shows a health bar and plays a death animation. Uses <see cref="Health"/> for
    /// slow / root.
    /// </summary>
    [RequireComponent(typeof(Health), typeof(Rigidbody2D))]
    public class TrapEnemy : MonoBehaviour
    {
        public Texture2D walkSheet;
        public Texture2D deathSheet;
        public int frameSize = 150;
        public float pixelsPerUnit = 36f;
        [Tooltip("Where the feet are inside a frame, 0..1 from the bottom.")]
        public float feetPivot = 0.33f;
        public float speed = 1.6f;
        public float walkFps = 10f;
        public Vector2[] path;

        public SpriteRenderer body;
        public Transform hpBar, hpFill;

        Health _health;
        Rigidbody2D _rb;
        Sprite[] _walk, _death;
        int _target;
        float _anim, _deathTime = -1f;

        public bool ReachedEnd { get; private set; }

        void Awake()
        {
            _health = GetComponent<Health>();
            _rb = GetComponent<Rigidbody2D>();
            _rb.gravityScale = 0f;
            _rb.freezeRotation = true;
            _health.Died += OnDied;
        }

        void Start()
        {
            _walk = Slice(walkSheet);
            _death = Slice(deathSheet);
            if (_walk.Length > 0) body.sprite = _walk[0];
            _health.CacheRenderers();
        }

        Sprite[] Slice(Texture2D sheet)
        {
            if (!sheet) return new Sprite[0];
            int n = sheet.width / frameSize;
            var frames = new Sprite[n];
            for (int i = 0; i < n; i++)
                frames[i] = Sprite.Create(sheet, new Rect(i * frameSize, 0, frameSize, frameSize),
                    new Vector2(0.5f, feetPivot), pixelsPerUnit, 0, SpriteMeshType.FullRect);
            return frames;
        }

        void FixedUpdate()
        {
            if (_health.IsDead || path == null || path.Length == 0) { _rb.linearVelocity = Vector2.zero; return; }
            Vector2 to = path[_target] - _rb.position;
            if (to.magnitude < 0.1f)
            {
                if (_target < path.Length - 1) _target++;
                else { ReachedEnd = true; Destroy(gameObject); return; }
                to = path[_target] - _rb.position;
            }
            _rb.linearVelocity = to.normalized * (speed * _health.SpeedMultiplier);
        }

        void Update()
        {
            if (_health.IsDead)
            {
                float t = Time.time - _deathTime;
                int f = Mathf.Min(_death.Length - 1, Mathf.FloorToInt(t * 10f));
                if (_death.Length > 0) body.sprite = _death[Mathf.Max(0, f)];
                if (t > 1.6f) Destroy(gameObject);
                return;
            }
            float mult = _health.SpeedMultiplier;
            _anim += Time.deltaTime * walkFps * Mathf.Max(0.15f, mult);
            if (_walk.Length > 0) body.sprite = _walk[Mathf.FloorToInt(_anim) % _walk.Length];
            if (Mathf.Abs(_rb.linearVelocity.x) > 0.05f) body.flipX = _rb.linearVelocity.x < 0f;

            if (hpFill)
            {
                float f = _health.Fraction;
                hpFill.localScale = new Vector3(f, 1f, 1f);
                hpFill.localPosition = new Vector3((f - 1f) * 0.5f, 0f, 0f);
                hpFill.GetComponent<SpriteRenderer>().color = Color.Lerp(new Color(0.85f, 0.2f, 0.2f), new Color(0.35f, 0.85f, 0.35f), f);
            }
        }

        void OnDied(Health h)
        {
            _deathTime = Time.time;
            _rb.linearVelocity = Vector2.zero;
            _rb.simulated = false;
            foreach (var c in GetComponentsInChildren<Collider2D>()) c.enabled = false;
            if (hpBar) hpBar.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (_walk != null) foreach (var s in _walk) if (s) Destroy(s);
            if (_death != null) foreach (var s in _death) if (s) Destroy(s);
        }
    }
}
