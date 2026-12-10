using System.Collections.Generic;
using UnityEngine;

namespace AncientDungeon.Traps
{
    /// <summary>Floor plate whose spikes shoot up on a rhythm and hurt whatever stands on the tile.</summary>
    public class SpikeFloorTrap : TrapBase
    {
        public SpriteRenderer spriteRenderer;
        [Tooltip("Frames from fully retracted to fully extended.")]
        public Sprite[] frames;
        public float period = 2.2f;
        public float upTime = 0.9f;
        public float riseTime = 0.12f;
        public float damage = 8f;
        public float hitCooldown = 0.6f;

        readonly List<Health> _hits = new();
        float _phase;

        void Start() => _phase = Random.value * period;

        void Update()
        {
            float t = Mathf.Repeat(Time.time + _phase, period);
            // 0..1 how far the spikes are out
            float e = t < riseTime ? t / riseTime
                    : t < upTime ? 1f
                    : t < upTime + riseTime ? 1f - (t - upTime) / riseTime
                    : 0f;
            if (frames != null && frames.Length > 0)
                spriteRenderer.sprite = frames[Mathf.Clamp(Mathf.RoundToInt(e * (frames.Length - 1)), 0, frames.Length - 1)];

            if (e < 0.66f) return;
            OverlapBox(transform.position, new Vector2(0.8f, 0.8f), _hits);
            foreach (var h in _hits) Hit(h, damage, hitCooldown);
        }
    }
}
