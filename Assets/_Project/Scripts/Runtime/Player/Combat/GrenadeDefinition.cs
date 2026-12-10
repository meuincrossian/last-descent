using LastDescent.Core;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>Bomb / grenade data. Receiving this item adds <see cref="ChargesPerItem"/> grenades.</summary>
    [CreateAssetMenu(menuName = "LastDescent/Player/Grenade", fileName = "Grenade_")]
    public class GrenadeDefinition : ItemDefinition
    {
        [SerializeField, Min(0f)] private float _damage = 40f;
        [SerializeField, Min(0.1f)] private float _radius = 2.2f;
        [SerializeField, Min(0f)] private float _knockback = 6f;
        [Tooltip("Max throw distance.")]
        [SerializeField, Min(0.5f)] private float _throwDistance = 6f;
        [Tooltip("Seconds in the air before it explodes.")]
        [SerializeField, Min(0.1f)] private float _flightTime = 0.6f;
        [SerializeField, Range(0f, 1f)] private float _shakeStrength = 0.6f;
        [SerializeField, Min(1)] private int _chargesPerItem = 2;
        [Tooltip("Pooled non-networked prefab with a Grenade component.")]
        [SerializeField] private Grenade _prefab;
        [Tooltip("Seconds it sits on the ground after landing before it goes off (0 = on landing). Sticky bomb.")]
        [SerializeField, Min(0f)] private float _fuseSeconds;
        [Tooltip("Speed multiplier applied to everything caught (0.6 = 40% slower). 1 = no slow. Slow net.")]
        [SerializeField, Range(0f, 1f)] private float _slowFactor = 1f;
        [SerializeField, Min(0f)] private float _slowSeconds;

        /// <summary>Damage at the centre.</summary>
        public float Damage => _damage;
        /// <summary>Explosion radius.</summary>
        public float Radius => _radius;
        /// <summary>Knockback impulse.</summary>
        public float Knockback => _knockback;
        /// <summary>Max throw distance.</summary>
        public float ThrowDistance => _throwDistance;
        /// <summary>Flight time.</summary>
        public float FlightTime => _flightTime;
        /// <summary>Shake strength 0..1.</summary>
        public float ShakeStrength => _shakeStrength;
        /// <summary>Grenades granted by one item.</summary>
        public int ChargesPerItem => _chargesPerItem;
        /// <summary>Visual + logic prefab.</summary>
        public Grenade Prefab => _prefab;
        /// <summary>Delay on the ground before exploding.</summary>
        public float FuseSeconds => _fuseSeconds;
        /// <summary>Slow applied to what it catches (1 = none).</summary>
        public float SlowFactor => _slowFactor;
        /// <summary>How long the slow lasts.</summary>
        public float SlowSeconds => _slowSeconds;

        /// <summary>
        /// Runtime variant of this bomb (same prefab and look) with other numbers, e.g. the Defender's sticky bomb
        /// and slow net built from the Attacker's bomb: <c>bomb.Variant("Sticky bomb", 60f, 2f, 1.5f, 1f, 0f)</c>.
        /// </summary>
        public GrenadeDefinition Variant(string displayName, float damage, float radius, float fuseSeconds,
            float slowFactor, float slowSeconds)
        {
            var v = Instantiate(this);
            v.name = displayName;
            v._damage = damage;
            v._radius = radius;
            v._fuseSeconds = fuseSeconds;
            v._slowFactor = slowFactor;
            v._slowSeconds = slowSeconds;
            v._knockback = damage > 0f ? _knockback : 0f;
            return v;
        }
    }
}
