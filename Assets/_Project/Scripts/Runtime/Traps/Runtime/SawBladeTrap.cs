using UnityEngine;

namespace LastDescent.Traps
{
    /// <summary>
    /// Lưỡi cưa — a spinning blade running back and forth along a 3-cell floor rail, cutting what it passes.
    /// The blade is a kinematic trigger driven by the shared clock, so it is in the same spot on every machine.
    /// Stats: Damage per cut, Cooldown = seconds between cuts on one target, Speed = cells per second.
    /// </summary>
    public class SawBladeTrap : ContactTrap
    {
        [Tooltip("Moving blade: kinematic Rigidbody2D + trigger + TrapTriggerRelay.")]
        [SerializeField] private Rigidbody2D _blade;
        [SerializeField] private SpriteRenderer _bladeRenderer;
        [SerializeField] private Sprite[] _spinFrames;
        [Tooltip("Rail length in cells; the trap origin is the rail centre.")]
        [SerializeField, Min(1f)] private float _railLength = 3f;
        [SerializeField, Min(0f)] private float _spinFps = 18f;

        private float _bladeY;

        protected override void Awake()
        {
            base.Awake();
            if (_blade) _bladeY = _blade.transform.localPosition.y;
        }

        /// <inheritdoc/>
        protected override void PhysicsStep(float dt)
        {
            if (!_blade) return;
            float x = TrapMotion.SawOffset(Age, Stats.Speed, _railLength);
            _blade.MovePosition((Vector2)transform.position + new Vector2(x, _bladeY));
        }

        private void Update()
        {
            if (_bladeRenderer && _spinFrames != null && _spinFrames.Length > 0)
                _bladeRenderer.sprite = _spinFrames[Mathf.FloorToInt(Time.time * _spinFps) % _spinFrames.Length];
        }

        /// <inheritdoc/>
        protected override void ServerTick(float dt)
        {
            var s = Stats;
            foreach (var h in Occupants) TryHit(h, s.Damage, s.Cooldown);
        }
    }
}
