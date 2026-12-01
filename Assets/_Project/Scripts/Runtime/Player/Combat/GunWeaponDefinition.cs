using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>Pistol, shotgun, rifle, bow, cannon: fires one or more projectiles.</summary>
    [CreateAssetMenu(menuName = "LastDescent/Player/Gun Weapon", fileName = "Gun_")]
    public class GunWeaponDefinition : WeaponDefinition
    {
        [Header("Projectile")]
        [Tooltip("Pooled prefab with a Projectile component (non-networked).")]
        [SerializeField] private Projectile _projectilePrefab;
        [SerializeField, Min(1f)] private float _projectileSpeed = 14f;
        [SerializeField, Min(1)] private int _pellets = 1;
        [Tooltip("Total fan angle the pellets are spread over.")]
        [SerializeField, Range(0f, 90f)] private float _spreadDegrees;
        [Tooltip("Random inaccuracy added to each pellet.")]
        [SerializeField, Range(0f, 30f)] private float _jitterDegrees = 3f;
        [Tooltip("Area damage on impact (cannon). 0 = single target.")]
        [SerializeField, Min(0f)] private float _splashRadius;
        [Tooltip("Distance from the player's feet the projectile starts at.")]
        [SerializeField] private Vector2 _muzzleOffset = new(0f, 0.6f);

        /// <summary>Projectile prefab.</summary>
        public Projectile ProjectilePrefab => _projectilePrefab;
        /// <summary>Units per second.</summary>
        public float ProjectileSpeed => _projectileSpeed;
        /// <summary>Projectiles per shot.</summary>
        public int Pellets => _pellets;
        /// <summary>Fan angle.</summary>
        public float SpreadDegrees => _spreadDegrees;
        /// <summary>Per-pellet inaccuracy.</summary>
        public float JitterDegrees => _jitterDegrees;
        /// <summary>Splash radius on impact.</summary>
        public float SplashRadius => _splashRadius;
        /// <summary>Spawn offset from the player's pivot.</summary>
        public Vector2 MuzzleOffset => _muzzleOffset;

        /// <inheritdoc/>
        public override bool IsRanged => true;

        /// <inheritdoc/>
        public override Weapon CreateRuntime() => new GunWeapon(this);
    }
}
