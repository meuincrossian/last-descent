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
    }
}
