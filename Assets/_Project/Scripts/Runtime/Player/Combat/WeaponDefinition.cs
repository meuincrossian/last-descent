using LastDescent.Core;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>
    /// Shared data of every weapon. Concrete types decide how an attack happens
    /// (<see cref="MeleeWeaponDefinition"/>, <see cref="GunWeaponDefinition"/>) and create the runtime <see cref="Weapon"/>.
    /// </summary>
    public abstract class WeaponDefinition : ItemDefinition
    {
        [Header("Attack")]
        [SerializeField, Min(0f)] private float _damage = 10f;
        [Tooltip("Attacks per second.")]
        [SerializeField, Min(0.05f)] private float _fireRate = 2f;
        [Tooltip("Energy spent per attack (0 = free).")]
        [SerializeField, Min(0)] private int _energyCost;
        [Tooltip("Melee reach or projectile max travel distance.")]
        [SerializeField, Min(0.1f)] private float _range = 1.5f;
        [SerializeField, Min(0f)] private float _knockback = 2f;
        [SerializeField, Range(0f, 1f)] private float _critChance = 0.1f;
        [SerializeField, Min(1f)] private float _critMultiplier = 2f;

        [Header("Feel")]
        [Tooltip("Distance the auto-aim looks for targets with this weapon.")]
        [SerializeField, Min(1f)] private float _autoAimRange = 8f;
        [Tooltip("Camera shake strength per attack (0..1).")]
        [SerializeField, Range(0f, 1f)] private float _shakeOnAttack;

        /// <summary>Damage per hit before crits.</summary>
        public float Damage => _damage;
        /// <summary>Attacks per second.</summary>
        public float FireRate => _fireRate;
        /// <summary>Energy per attack.</summary>
        public int EnergyCost => _energyCost;
        /// <summary>Reach (melee) or max travel (projectile).</summary>
        public float Range => _range;
        /// <summary>Impulse applied to targets.</summary>
        public float Knockback => _knockback;
        /// <summary>Chance 0..1 of a critical hit.</summary>
        public float CritChance => _critChance;
        /// <summary>Damage multiplier on crit.</summary>
        public float CritMultiplier => _critMultiplier;
        /// <summary>Auto-aim search radius.</summary>
        public float AutoAimRange => _autoAimRange;
        /// <summary>Shake strength per attack.</summary>
        public float ShakeOnAttack => _shakeOnAttack;
        /// <summary>True if the character should use the "blaster" look while holding it.</summary>
        public abstract bool IsRanged { get; }

        /// <summary>Create the runtime object that performs attacks with this data.</summary>
        public abstract Weapon CreateRuntime();
    }
}
