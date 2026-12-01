using LastDescent.Core;

namespace LastDescent.Flow
{
    /// <summary>What a player death means in the current phase.</summary>
    public enum DeathOutcome : byte
    {
        /// <summary>The run is already over.</summary>
        Ignore = 0,
        /// <summary>Normal rooms: one death fails the whole team.</summary>
        Defeat = 1,
        /// <summary>Boss room: the player is downed and can be revived.</summary>
        Downed = 2,
    }

    /// <summary>Lose rules from the GDD ("cơ chế sinh tồn"). Pure C#.</summary>
    public static class SurvivalRules
    {
        /// <summary>Outcome of a player dying during <paramref name="phase"/>.</summary>
        public static DeathOutcome OnPlayerDied(RoundPhase phase)
        {
            if (PhaseTable.IsTerminal(phase)) return DeathOutcome.Ignore;
            return PhaseTable.AllowsRevive(phase) ? DeathOutcome.Downed : DeathOutcome.Defeat;
        }

        /// <summary>True when every player is down or dead (boss room defeat).</summary>
        public static bool IsTeamWiped(int playerCount, int downCount) => playerCount > 0 && downCount >= playerCount;
    }

    /// <summary>State of a revive attempt after one tick.</summary>
    public enum ReviveState : byte { Idle, Reviving, Completed, Cancelled }

    /// <summary>
    /// Progress of reviving one downed player: the partner must stay in range (and alive) for
    /// <see cref="Duration"/> seconds; leaving or dying resets progress. Pure C#.
    /// </summary>
    public sealed class ReviveTimer
    {
        /// <summary>Seconds needed (GDD: 5).</summary>
        public float Duration { get; }
        /// <summary>Seconds accumulated.</summary>
        public float Elapsed { get; private set; }
        /// <summary>0..1.</summary>
        public float Progress => Duration > 0f ? System.Math.Min(1f, Elapsed / Duration) : 1f;
        /// <summary>True once the revive went through.</summary>
        public bool IsDone { get; private set; }

        /// <summary>Create a timer for <paramref name="duration"/> seconds.</summary>
        public ReviveTimer(float duration) => Duration = System.Math.Max(0f, duration);

        /// <summary>Advance by <paramref name="dt"/>. <paramref name="reviverPresent"/> = a living partner is in range.</summary>
        public ReviveState Tick(float dt, bool reviverPresent)
        {
            if (IsDone) return ReviveState.Completed;
            if (!reviverPresent)
            {
                bool wasReviving = Elapsed > 0f;
                Elapsed = 0f;
                return wasReviving ? ReviveState.Cancelled : ReviveState.Idle;
            }
            Elapsed += System.Math.Max(0f, dt);
            if (Elapsed >= Duration) { IsDone = true; return ReviveState.Completed; }
            return ReviveState.Reviving;
        }

        /// <summary>Start over (player downed again).</summary>
        public void Reset() { Elapsed = 0f; IsDone = false; }
    }
}
