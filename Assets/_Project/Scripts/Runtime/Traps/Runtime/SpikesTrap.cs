using UnityEngine;

namespace LastDescent.Traps
{
    /// <summary>
    /// Bẫy gai — floor plate whose spikes shoot up on a rhythm and hit every enemy on the tile once per thrust.
    /// Stats: Damage per thrust, Cooldown = cycle period, Duration = time the spikes stay up.
    /// </summary>
    public class SpikesTrap : ContactTrap
    {
        [SerializeField] private SpriteRenderer _sprite;
        [Tooltip("Frames from fully retracted to fully extended.")]
        [SerializeField] private Sprite[] _frames;
        [SerializeField, Min(0.01f)] private float _riseTime = 0.12f;
        [Tooltip("Spikes hurt once extended at least this much (0..1).")]
        [SerializeField, Range(0f, 1f)] private float _hurtThreshold = 0.66f;

        private float Extension
        {
            get
            {
                var s = Stats;
                // Offset each trap's rhythm a little so a row of spikes ripples instead of firing together.
                float phase = (NetworkObjectId % 7) * 0.13f * s.Cooldown;
                return TrapMotion.SpikeExtension(Age + phase, s.Cooldown, s.Duration, _riseTime);
            }
        }

        private void Update()
        {
            if (!_sprite || _frames == null || _frames.Length == 0) return;
            int i = Mathf.Clamp(Mathf.RoundToInt(Extension * (_frames.Length - 1)), 0, _frames.Length - 1);
            _sprite.sprite = _frames[i];
        }

        /// <inheritdoc/>
        protected override void ServerTick(float dt)
        {
            if (Occupants.Count == 0 || Extension < _hurtThreshold) return;
            var s = Stats;
            // one hit per thrust: the per-target cooldown outlasts the time the spikes stay up
            float cooldown = Mathf.Max(0.05f, s.Duration + _riseTime * 2f);
            foreach (var h in Occupants) TryHit(h, s.Damage, cooldown);
        }
    }
}
