using LastDescent.Core;

namespace LastDescent.Audio
{
    /// <summary>Music moods.</summary>
    public enum MusicTrack
    {
        None = 0,
        Lobby = 1,
        Combat = 2,
        Tension = 3,
        Calm = 4,
        Boss = 5,
        Victory = 6,
        Defeat = 7,
        /// <summary>The MAYA TEMPLE puzzle map (no run phases there).</summary>
        Puzzle = 8,
    }

    /// <summary>Pure mapping from run phase to music mood.</summary>
    public static class MusicPhaseMap
    {
        /// <summary>The mood for <paramref name="phase"/>.</summary>
        public static MusicTrack TrackFor(RoundPhase phase) => phase switch
        {
            RoundPhase.Lobby => MusicTrack.Lobby,
            RoundPhase.Round1Easy => MusicTrack.Combat,
            RoundPhase.RoleSplit => MusicTrack.Tension,
            RoundPhase.Round2Medium => MusicTrack.Combat,
            RoundPhase.Round3Hard => MusicTrack.Combat,
            RoundPhase.Reunion => MusicTrack.Calm,
            RoundPhase.Trader => MusicTrack.Calm,
            RoundPhase.BossVestibule => MusicTrack.Tension,
            RoundPhase.Round4Boss => MusicTrack.Boss,
            RoundPhase.Victory => MusicTrack.Victory,
            RoundPhase.Defeat => MusicTrack.Defeat,
            _ => MusicTrack.None,
        };
    }
}
