using System.Collections.Generic;
using UnityEngine;

namespace LastDescent.Boss
{
    /// <summary>All tunables of the Guardian fight. One asset: <c>Assets/_Project/Data/Boss/Guardian.asset</c>.</summary>
    [CreateAssetMenu(menuName = "LastDescent/Boss/Boss Definition", fileName = "BossDefinition")]
    public class BossDefinition : ScriptableObject
    {
        [Header("Body")]
        [SerializeField, Min(1f)] private float _maxHealth = 2400f;
        [SerializeField, Min(0f)] private float _moveSpeed = 2.2f;
        [Tooltip("The boss stops walking when the target is this close.")]
        [SerializeField, Min(0f)] private float _preferredDistance = 2.5f;
        [SerializeField, Min(0f)] private float _contactDamage = 12f;
        [SerializeField, Min(0f)] private float _contactKnockback = 6f;
        [SerializeField, Min(0.05f)] private float _contactCooldown = 0.8f;

        [Header("Phases")]
        [Tooltip("Phase 2 starts when HP fraction drops to this value.")]
        [SerializeField, Range(0f, 1f)] private float _phase2HealthFraction = 0.5f;
        [Tooltip("Multiplies windup/recover/idle/cooldown times in phase 2 (<1 = faster).")]
        [SerializeField, Range(0.2f, 1f)] private float _phase2Tempo = 0.75f;
        [SerializeField, Min(1f)] private float _phase2MoveSpeedMultiplier = 1.25f;
        [Tooltip("Extra projectiles per ring in phase 2.")]
        [SerializeField, Min(0)] private int _phase2ExtraProjectiles = 6;

        [Header("Armor (shield pool, one quarter per pylon)")]
        [Tooltip("Armor each pylon grants when the fight starts.")]
        [SerializeField, Min(0f)] private float _armorPerPylon = 150f;
        [Tooltip("Armor each still-standing pylon adds at the escalation time (30 s).")]
        [SerializeField, Min(0f)] private float _escalationArmorPerPylon = 150f;
        [SerializeField, Min(0f)] private float _armorRegenPerPylonPerSecond = 12f;
        [Tooltip("Seconds without armor hits before armor regenerates.")]
        [SerializeField, Min(0f)] private float _armorRegenDelay = 4f;
        [SerializeField, Min(1f)] private float _pylonMaxHealth = 320f;
        [Tooltip("Every time the boss loses this fraction of its max HP, one standing pylon breaks (0.25 = at 75/50/25%). 0 = off.")]
        [SerializeField, Range(0f, 1f)] private float _pylonBreakStep = 0.25f;

        [Header("Timeline (seconds after the intro)")]
        [SerializeField, Min(0f)] private float _firstSpawnsTime = 10f;
        [SerializeField, Min(0f)] private float _escalationTime = 30f;
        [Tooltip("Soft enrage time. 0 = never.")]
        [SerializeField, Min(0f)] private float _enrageTime = 180f;
        [SerializeField, Range(0.2f, 1f)] private float _enrageTempo = 0.7f;
        [SerializeField, Min(1f)] private float _enrageMoveSpeedMultiplier = 1.3f;

        [Header("Attack loop")]
        [SerializeField] private Vector2 _idleTimeRange = new(1.2f, 2.2f);
        [SerializeField] private List<BossAttack> _attacks = new();

        [Header("Presentation")]
        [SerializeField, Min(0f)] private float _introDuration = 2.5f;
        [SerializeField, Min(0f)] private float _deathSequenceDuration = 3f;

        /// <summary>Boss HP.</summary>
        public float MaxHealth => _maxHealth;
        /// <summary>Walk speed (units/s).</summary>
        public float MoveSpeed => _moveSpeed;
        /// <summary>Stop distance to the target.</summary>
        public float PreferredDistance => _preferredDistance;
        /// <summary>Damage when a player touches the boss.</summary>
        public float ContactDamage => _contactDamage;
        /// <summary>Knockback of body contact.</summary>
        public float ContactKnockback => _contactKnockback;
        /// <summary>Seconds between two contact hits on the same player.</summary>
        public float ContactCooldown => _contactCooldown;
        /// <summary>HP fraction that starts phase 2.</summary>
        public float Phase2HealthFraction => _phase2HealthFraction;
        /// <summary>Time multiplier in phase 2.</summary>
        public float Phase2Tempo => _phase2Tempo;
        /// <summary>Move speed multiplier in phase 2.</summary>
        public float Phase2MoveSpeedMultiplier => _phase2MoveSpeedMultiplier;
        /// <summary>Extra projectiles per ring in phase 2.</summary>
        public int Phase2ExtraProjectiles => _phase2ExtraProjectiles;
        /// <summary>Starting armor per pylon.</summary>
        public float ArmorPerPylon => _armorPerPylon;
        /// <summary>Armor added per pylon at escalation.</summary>
        public float EscalationArmorPerPylon => _escalationArmorPerPylon;
        /// <summary>Armor regen per active pylon per second.</summary>
        public float ArmorRegenPerPylonPerSecond => _armorRegenPerPylonPerSecond;
        /// <summary>Delay before regen.</summary>
        public float ArmorRegenDelay => _armorRegenDelay;
        /// <summary>HP of each pylon.</summary>
        public float PylonMaxHealth => _pylonMaxHealth;
        /// <summary>HP fraction lost per forced pylon break (0 = off).</summary>
        public float PylonBreakStep => _pylonBreakStep;
        /// <summary>When pylons start spawning (10 s).</summary>
        public float FirstSpawnsTime => _firstSpawnsTime;
        /// <summary>When spawns ramp up and armor grows (30 s).</summary>
        public float EscalationTime => _escalationTime;
        /// <summary>Enrage time, or +inf when disabled.</summary>
        public float EnrageTime => _enrageTime > 0f ? _enrageTime : float.PositiveInfinity;
        /// <summary>Time multiplier after enrage.</summary>
        public float EnrageTempo => _enrageTempo;
        /// <summary>Move speed multiplier after enrage.</summary>
        public float EnrageMoveSpeedMultiplier => _enrageMoveSpeedMultiplier;
        /// <summary>Random idle time between attacks (x = min, y = max).</summary>
        public Vector2 IdleTimeRange => _idleTimeRange;
        /// <summary>Attack patterns (weights and cooldowns live on each attack asset).</summary>
        public IReadOnlyList<BossAttack> Attacks => _attacks;
        /// <summary>Length of the intro (camera focus + roar).</summary>
        public float IntroDuration => _introDuration;
        /// <summary>Length of the death FX before <see cref="BossEncounter.Defeated"/>.</summary>
        public float DeathSequenceDuration => _deathSequenceDuration;

        /// <summary>Phase for an HP fraction: 1 above the threshold, 2 at or below it.</summary>
        public static int PhaseFor(float healthFraction, float phase2Fraction) => healthFraction <= phase2Fraction ? 2 : 1;

        /// <summary>
        /// How many pylons must be broken once the boss is at <paramref name="healthFraction"/>: one per
        /// <paramref name="step"/> of max HP lost, capped at <paramref name="pylonCount"/>.
        /// </summary>
        public static int PylonsBrokenAt(float healthFraction, float step, int pylonCount)
        {
            if (step <= 0f || pylonCount <= 0) return 0;
            float lost = 1f - Mathf.Clamp01(healthFraction);
            return Mathf.Clamp(Mathf.FloorToInt(lost / step + 1e-4f), 0, pylonCount);
        }

#if UNITY_EDITOR
        /// <summary>Editor builder: replace the attack list.</summary>
        public void EditorSetAttacks(IEnumerable<BossAttack> attacks) { _attacks = new List<BossAttack>(attacks); }
#endif
    }
}
