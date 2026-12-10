using UnityEngine;

namespace LastDescent.Flow
{
    /// <summary>Every tunable number of the run flow (timings, revive, rewards).</summary>
    [CreateAssetMenu(menuName = "LastDescent/Flow/Flow Tuning", fileName = "FlowTuning")]
    public class FlowTuning : ScriptableObject
    {
        [Header("Players")]
        [Tooltip("Players needed before the lobby can start round 1 (2 for co-op; set 1 to test alone).")]
        [Min(1)] public int MinPlayers = 2;
        [Tooltip("Skip the lobby and the easy room: both players start in corridor 2, the first one through its gate becomes the Attacker (like the prototype).")]
        public bool SkipOpeningRound; // false: the run starts in the lobby and round 1 (design doc); true = prototype corridor start
        [Tooltip("Where the players stand when the opening round is skipped (corridor 2, before the role-split gate).")]
        public Vector2 CorridorStart = new(68f, 33.5f);
        [Tooltip("How far past the corridor-2 entrance gate a player must be to count as crossing it.")]
        [Min(0f)] public float GateCrossMargin = 0.6f;

        [Header("Pillars")]
        [Tooltip("Seconds a pillar rests after its room is won before corridor pressure starts (GDD 'trụ dừng').")]
        [Min(0f)] public float PillarRestSeconds = 6f;
        [Tooltip("Seconds the Defender gets to walk to corridor 3 before pressure starts anyway.")]
        [Min(0f)] public float DefenderRelocateTimeout = 25f;
        [Tooltip("Missing spawner (feature not merged yet): pretend the fight lasted this long.")]
        [Min(0f)] public float MissingSpawnerFallbackSeconds = 3f;

        [Header("Shards & story beats")]
        [Tooltip("Glow time before a shard flies to its collector (GDD ~1 s).")]
        [Min(0f)] public float ShardGlowSeconds = 1f;
        [Tooltip("Strength 0..1 of the dungeon tremor after round 1.")]
        [Range(0f, 1f)] public float TremorStrength = 0.8f;
        [Min(0f)] public float TremorSeconds = 1.5f;
        [Tooltip("Strength 0..1 of the gate slam at the role split.")]
        [Range(0f, 1f)] public float GateSlamStrength = 0.5f;
        [Tooltip("Duration of the three-beam resonance before the boss gate opens.")]
        [Min(0f)] public float ResonanceSeconds = 2f;
        [Tooltip("Seconds to wait for stragglers once someone enters the boss room.")]
        [Min(0f)] public float BossGatherSeconds = 4f;
        [Tooltip("Duration of the Ancient Seal assembly cinematic.")]
        [Min(0f)] public float SealAssemblySeconds = 4.5f;
        [Tooltip("Gold each player gets from the sealed altar.")]
        [Min(0)] public int AltarGold = 100;

        [Header("Revive (boss room)")]
        [Tooltip("Seconds the partner must stay within ReviveRadius of the downed player (they can move and fight meanwhile).")]
        [Min(0f)] public float ReviveSeconds = 5f;
        [Tooltip("World units: a living partner this close to the downed player revives them automatically.")]
        [Min(0.1f)] public float ReviveRadius = 2f;
        [Tooltip("HP fraction of the (reduced) max the revived player comes back with.")]
        [Range(0.05f, 1f)] public float ReviveHealthFraction = 0.5f;
        [Tooltip("Max HP lost per revive (GDD: 20%).")]
        [Range(0f, 0.9f)] public float ReviveMaxHealthPenalty = 0.2f;

        [Header("End of run")]
        [Tooltip("Seconds between Defeat and the run restarting.")]
        [Min(0f)] public float RestartDelay = 4f;

        [Header("Round rewards")]
        [Tooltip("Gold each player receives automatically when a round is cleared (round 1 easy, 2 medium, 3 hard).")]
        [Min(0)] public int RoundClearGold = 40;
    }
}
