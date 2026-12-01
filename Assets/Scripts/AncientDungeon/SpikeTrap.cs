using UnityEngine;

namespace AncientDungeon
{
    /// <summary>Spike trap cycling off/on. While on, calls TakeDamage(int) on anything standing in it.</summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class SpikeTrap : MonoBehaviour
    {
        public SpriteRenderer spriteRenderer;
        public Sprite offSprite, onSprite;
        public float period = 2.4f;
        public float onTime = 1f;
        public float phase;
        public int damage = 1;
        public float hitCooldown = 0.6f;

        BoxCollider2D _col;
        float _nextHit;
        public bool IsOn { get; private set; }

        void Awake()
        {
            _col = GetComponent<BoxCollider2D>();
            _col.isTrigger = true;
        }

        void Update()
        {
            bool on = Mathf.Repeat(Time.time + phase, period) < onTime;
            if (on == IsOn) return;
            IsOn = on;
            if (spriteRenderer) spriteRenderer.sprite = on ? onSprite : offSprite;
            if (on) _nextHit = 0f;
        }

        void OnTriggerStay2D(Collider2D other)
        {
            if (!IsOn || Time.time < _nextHit) return;
            _nextHit = Time.time + hitCooldown;
            other.SendMessageUpwards("TakeDamage", damage, SendMessageOptions.DontRequireReceiver);
        }
    }
}
