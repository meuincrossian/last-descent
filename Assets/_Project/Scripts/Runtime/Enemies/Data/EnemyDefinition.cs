using System.Collections.Generic;
using UnityEngine;

namespace LastDescent.Enemies
{
    /// <summary>All tunable numbers and art references for one enemy type.</summary>
    [CreateAssetMenu(menuName = "LastDescent/Enemies/Enemy Definition", fileName = "Enemy_")]
    public class EnemyDefinition : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string _displayName = "Enemy";
        [Tooltip("pixelfx id played where a melee attack lands (empty = none). See LastDescent.FX.PixelFxId.")]
        [SerializeField] private string _attackFx = "";
        [Tooltip("pixelfx id played when this enemy dies (empty = the default poof).")]
        [SerializeField] private string _deathFx = "";
        [Tooltip("Networked enemy prefab (root has NetworkObject + Enemy) that the pillars spawn.")]
        [SerializeField] private GameObject _prefab;
        [Tooltip("Art pack visual nested under the enemy prefab (sprite + Animator).")]
        [SerializeField] private GameObject _visualPrefab;
        [SerializeField] private RuntimeAnimatorController _animatorController;
        [SerializeField] private EnemyTier _tiers = EnemyTier.Easy;

        [Header("Body")]
        [SerializeField, Min(1f)] private float _maxHealth = 30f;
        [SerializeField, Min(0f)] private float _moveSpeed = 2.5f;
        [Tooltip("Units/s² used to steer toward the desired velocity (lower = more knockback slide).")]
        [SerializeField, Min(1f)] private float _acceleration = 25f;
        [Tooltip("0 = full knockback, 1 = immovable. Baked into Health's knockback scale by the builder.")]
        [SerializeField, Range(0f, 1f)] private float _knockbackResistance;
        [Tooltip("Effective knockback impulse (after resistance) that staggers the enemy.")]
        [SerializeField, Min(0f)] private float _stunKnockbackThreshold = 6f;
        [SerializeField, Min(0f)] private float _stunDuration = 0.45f;

        [Header("Senses")]
        [SerializeField, Min(0f)] private float _aggroRadius = 7f;
        [Tooltip("Smaller aggro radius while marching down a corridor toward the goal.")]
        [SerializeField, Min(0f)] private float _corridorAggroRadius = 3.5f;

        [Header("Attack")]
        [SerializeField] private EnemyAttackType _attackType = EnemyAttackType.Melee;
        [SerializeField, Min(0f)] private float _attackDamage = 10f;
        [SerializeField, Min(0f)] private float _attackKnockback = 3f;
        [Tooltip("Distance at which the enemy stops and starts its attack.")]
        [SerializeField, Min(0.1f)] private float _attackRange = 1f;
        [Tooltip("Melee hit circle radius (centred half the range in front).")]
        [SerializeField, Min(0.1f)] private float _meleeHitRadius = 0.7f;
        [SerializeField, Min(0f)] private float _cooldown = 1.2f;
        [Tooltip("Telegraph time before the strike: the attack animation plays and the sprite is tinted.")]
        [SerializeField, Min(0f)] private float _windup = 0.45f;
        [SerializeField, Min(0f)] private float _recover = 0.35f;
        [Tooltip("Impulse toward the target on strike (slime hop). 0 = none.")]
        [SerializeField, Min(0f)] private float _lungeImpulse;
        [SerializeField] private ProjectileSettings _projectile = new();

        [Header("Contact")]
        [Tooltip("Damage when the body touches a player (OnCollisionStay2D). 0 = none.")]
        [SerializeField, Min(0f)] private float _contactDamage;
        [SerializeField, Min(0.1f)] private float _contactInterval = 0.8f;

        [Header("Death & rewards")]
        [SerializeField, Min(0f)] private float _deathDuration = 0.8f;
        [SerializeField, Min(0)] private int _goldValue = 3;
        [Tooltip("Networked gold coin (GoldPickup) dropped on death; it flies to the killer. Empty = gold goes straight to the wallet.")]
        [SerializeField] private GameObject _goldPickup;
        [Tooltip("Scrap given to the Defender when this enemy dies during corridor pressure.")]
        [SerializeField, Min(0)] private int _scrapValue = 2;
        [Tooltip("Pickup prefabs come from another feature; the lead wires them.")]
        [SerializeField] private List<LootEntry> _dropTable = new();

        /// <summary>Name for UI/debug.</summary>
        public string DisplayName => _displayName;
        /// <summary>pixelfx id for a landed melee attack (may be empty).</summary>
        public string AttackFx => _attackFx;
        /// <summary>pixelfx id for the death (may be empty).</summary>
        public string DeathFx => _deathFx;
        /// <summary>Networked prefab to spawn.</summary>
        public GameObject Prefab => _prefab;
        /// <summary>Art pack visual prefab.</summary>
        public GameObject VisualPrefab => _visualPrefab;
        /// <summary>Animator controller from the art pack.</summary>
        public RuntimeAnimatorController AnimatorController => _animatorController;
        /// <summary>Tiers this enemy belongs to.</summary>
        public EnemyTier Tiers => _tiers;
        /// <summary>Max HP.</summary>
        public float MaxHealth => _maxHealth;
        /// <summary>Walk speed (units/s) before status multipliers.</summary>
        public float MoveSpeed => _moveSpeed;
        /// <summary>Steering acceleration.</summary>
        public float Acceleration => _acceleration;
        /// <summary>0..1 knockback resistance.</summary>
        public float KnockbackResistance => _knockbackResistance;
        /// <summary>Effective knockback that triggers <see cref="StunnedState"/>.</summary>
        public float StunKnockbackThreshold => _stunKnockbackThreshold;
        /// <summary>Stagger length.</summary>
        public float StunDuration => _stunDuration;
        /// <summary>Target search radius.</summary>
        public float AggroRadius => _aggroRadius;
        /// <summary>Target search radius in corridor mode.</summary>
        public float CorridorAggroRadius => _corridorAggroRadius;
        /// <summary>Melee or ranged.</summary>
        public EnemyAttackType AttackType => _attackType;
        /// <summary>Damage per strike / projectile.</summary>
        public float AttackDamage => _attackDamage;
        /// <summary>Knockback impulse dealt.</summary>
        public float AttackKnockback => _attackKnockback;
        /// <summary>Attack start distance.</summary>
        public float AttackRange => _attackRange;
        /// <summary>Melee hit circle radius.</summary>
        public float MeleeHitRadius => _meleeHitRadius;
        /// <summary>Seconds between attacks (from strike to next strike).</summary>
        public float Cooldown => _cooldown;
        /// <summary>Telegraph length.</summary>
        public float Windup => _windup;
        /// <summary>Pause after the strike.</summary>
        public float Recover => _recover;
        /// <summary>Hop impulse on strike.</summary>
        public float LungeImpulse => _lungeImpulse;
        /// <summary>Ranged settings.</summary>
        public ProjectileSettings Projectile => _projectile;
        /// <summary>Touch damage.</summary>
        public float ContactDamage => _contactDamage;
        /// <summary>Seconds between touch hits.</summary>
        public float ContactInterval => _contactInterval;
        /// <summary>Corpse time before despawn.</summary>
        public float DeathDuration => _deathDuration;
        /// <summary>Gold to the killer.</summary>
        public int GoldValue => _goldValue;
        /// <summary>Gold coin prefab dropped on death (may be null).</summary>
        public GameObject GoldPickup => _goldPickup;
        /// <summary>Scrap to the Defender (corridor kills).</summary>
        public int ScrapValue => _scrapValue;
        /// <summary>Drop table.</summary>
        public IReadOnlyList<LootEntry> DropTable => _dropTable;
    }
}
