using System.Collections.Generic;
using UnityEngine;

namespace AncientDungeon.Traps
{
    /// <summary>
    /// Single-use bear trap: snaps shut on the first enemy to step on it, deals heavy damage and pins it in
    /// place for good (it can't walk away). Once the pinned enemy dies the spent trap fades out and frees its tile.
    /// The jaws animate through <see cref="snapFrames"/> (open → closed) when they snap.
    /// </summary>
    public class BearTrap : TrapBase
    {
        public SpriteRenderer spriteRenderer;
        public Sprite openSprite, closedSprite;
        [Tooltip("Frames from fully open to fully shut. Falls back to open/closed sprites if empty.")]
        public Sprite[] snapFrames;
        public float snapTime = 0.1f;
        public float damage = 25f;
        [Tooltip("How fast the victim is dragged onto the jaws after the snap.")]
        public float pullSpeed = 6f;
        [Tooltip("Seconds the spent trap lingers after its victim dies before fading away.")]
        public float spentLinger = 1.2f;
        public float fadeTime = 0.6f;

        readonly List<Health> _hits = new();
        float _snappedAt = -1f, _victimGoneAt = -1f;
        Health _victim;
        Rigidbody2D _victimBody;
        Vector3 _basePos;

        public bool Armed => _snappedAt < 0f;
        /// <summary>The enemy currently pinned by the jaws (null before the snap or once it is dead).</summary>
        public Health Victim => _victim && !_victim.IsDead ? _victim : null;

        Sprite[] Frames => snapFrames != null && snapFrames.Length > 0 ? snapFrames : new[] { openSprite, closedSprite };

        void Start()
        {
            _basePos = spriteRenderer.transform.localPosition;
            spriteRenderer.sprite = Frames[0];
        }

        void Update()
        {
            var frames = Frames;
            if (Armed)
            {
                if (OverlapBox(transform.position, new Vector2(0.6f, 0.6f), _hits) == 0) return;
                _victim = _hits[0];
                _victimBody = _victim.GetComponent<Rigidbody2D>();
                Hit(_victim, damage, 0f);
                _victim.Root(Mathf.Infinity);           // pinned for good
                Pin(_victim);
                _snappedAt = Time.time;
                return;
            }

            // snap animation, then stay shut
            float shut = Mathf.Clamp01((Time.time - _snappedAt) / Mathf.Max(0.01f, snapTime));
            spriteRenderer.sprite = frames[Mathf.Clamp(Mathf.RoundToInt(shut * (frames.Length - 1)), 0, frames.Length - 1)];

            bool holding = _victim && !_victim.IsDead;
            if (holding)
            {
                // drag the victim onto the jaws and nail it there; the jaws shake while it struggles
                Vector2 target = transform.position;
                if (_victimBody)
                {
                    _victimBody.linearVelocity = Vector2.zero;
                    _victimBody.position = Vector2.MoveTowards(_victimBody.position, target, pullSpeed * Time.deltaTime);
                }
                else _victim.transform.position = Vector2.MoveTowards(_victim.transform.position, target, pullSpeed * Time.deltaTime);
                spriteRenderer.transform.localPosition = _basePos + (Vector3)(Random.insideUnitCircle * 0.03f);
                return;
            }

            // victim gone: the spent trap lingers a moment, fades out and removes itself.
            // (Other enemies walk over a spent trap; it only ever catches one.)
            spriteRenderer.transform.localPosition = _basePos;
            if (_victimGoneAt < 0f) _victimGoneAt = Time.time;
            float t = Time.time - _victimGoneAt - spentLinger;
            if (t > 0f)
            {
                var c = spriteRenderer.color;
                c.a = Mathf.Clamp01(1f - t / Mathf.Max(0.01f, fadeTime));
                spriteRenderer.color = c;
                if (c.a <= 0f) Destroy(gameObject);
            }
        }

        /// <summary>
        /// Makes the victim immovable: its body becomes kinematic (the crowd behind can't shove it off the
        /// jaws) and its colliders become triggers (the crowd walks through instead of piling up). Traps
        /// still find it, because their overlap queries include triggers.
        /// </summary>
        static void Pin(Health victim)
        {
            var rb = victim.GetComponent<Rigidbody2D>();
            if (rb)
            {
                rb.linearVelocity = Vector2.zero;
                rb.bodyType = RigidbodyType2D.Kinematic;
            }
            foreach (var c in victim.GetComponentsInChildren<Collider2D>()) c.isTrigger = true;
        }
    }
}
