using UnityEngine;

namespace LastDescent.Bot
{
    /// <summary>Tunables for the AI teammate.</summary>
    [CreateAssetMenu(menuName = "LastDescent/Bot/Bot Settings", fileName = "BotSettings")]
    public class BotSettings : ScriptableObject
    {
        [Header("Timing")]
        [Tooltip("Seconds after spawning before the bot starts acting.")]
        [Min(0f)] public float StartDelay = 3f;
        [Tooltip("The bot walks where the partner was this many seconds ago.")]
        [Min(0f)] public float FollowDelay = 3f;
        [Tooltip("Seconds between decisions.")]
        [Min(0.02f)] public float ThinkInterval = 0.15f;

        [Header("Distances")]
        [Tooltip("Stop following when this close to the partner.")]
        [Min(0f)] public float FollowStopDistance = 1.6f;
        [Tooltip("Teleport-free catch-up: follow the partner directly beyond this distance.")]
        [Min(0f)] public float FollowDirectDistance = 9f;
        [Tooltip("Enemies inside this radius are fought.")]
        [Min(0f)] public float AggroRadius = 7f;
        [Tooltip("Hold Fire when an enemy is inside this radius (weapons auto-aim).")]
        [Min(0f)] public float FireRange = 6.5f;
        [Tooltip("Attacker backs off from enemies closer than this.")]
        [Min(0f)] public float KiteDistance = 2.5f;
        [Tooltip("Preferred distance to enemies while fighting at range.")]
        [Min(0f)] public float PreferredRange = 4.5f;
        [Tooltip("Defender fights enemies closer than this instead of building.")]
        [Min(0f)] public float DefendFightRadius = 4.5f;
        [Tooltip("While fighting, never stray farther than this from the partner (together phases).")]
        [Min(0f)] public float LeashDistance = 8f;
        [Tooltip("Search radius for chests / boss / pylons.")]
        [Min(0f)] public float SearchRadius = 16f;
        [Tooltip("Interact when this close to a chest.")]
        [Min(0f)] public float InteractDistance = 1.2f;
        [Tooltip("Stand this close to a downed partner to revive.")]
        [Min(0f)] public float ReviveDistance = 0.9f;

        [Header("Reflexes")]
        [Tooltip("Drink a potion below this HP fraction.")]
        [Range(0f, 1f)] public float PotionHealthFraction = 0.35f;
        [Tooltip("Seconds between potion attempts.")]
        [Min(0f)] public float PotionCooldown = 8f;
        [Tooltip("Dodge enemy projectiles that come within this radius.")]
        [Min(0f)] public float DodgeRadius = 2f;
        [Tooltip("Seconds between dodges.")]
        [Min(0f)] public float DodgeCooldown = 1.5f;

        [Header("Traps (Defender)")]
        [Tooltip("Try building only with at least this much Scrap.")]
        [Min(0)] public int MinScrapToBuild = 10;
        [Tooltip("Seconds between build attempts.")]
        [Min(0f)] public float BuildInterval = 1.5f;
        [Tooltip("Trap slots (1-6) the bot cycles through.")]
        public int[] TrapSlots = { 1, 2, 3 };
        [Tooltip("Trap grid cell size (must match the Traps feature).")]
        [Min(0.1f)] public float CellSize = 1f;
        [Tooltip("Grid origin (cells are aligned to it).")]
        public Vector2 GridOrigin = Vector2.zero;
        [Tooltip("Minimum spacing between traps, in cells.")]
        [Min(1)] public int TrapSpacing = 2;
        [Tooltip("How many rows above/below the corridor center line the bot may use.")]
        [Min(0)] public int MaxRowsFromCenter = 1;

        [Header("Steering")]
        [Tooltip("Whisker length for wall avoidance when there is no navmesh.")]
        [Min(0f)] public float AvoidDistance = 1.2f;
        [Tooltip("Body radius for steering casts.")]
        [Min(0.05f)] public float BodyRadius = 0.3f;

        /// <summary>Thresholds for the pure state machine.</summary>
        public BotThresholds ToThresholds() => new()
        {
            StartDelay = StartDelay, AggroRadius = AggroRadius, KiteDistance = KiteDistance,
            DefendFightRadius = DefendFightRadius,
        };
    }
}
