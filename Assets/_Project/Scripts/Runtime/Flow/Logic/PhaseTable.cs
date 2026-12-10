using LastDescent.Core;

namespace LastDescent.Flow
{
    /// <summary>
    /// The legal order of <see cref="RoundPhase"/> values in one run. Pure C# so the
    /// transition table is unit-testable; <see cref="RunDirector"/> refuses anything else.
    /// </summary>
    public static class PhaseTable
    {
        private static readonly RoundPhase[] Order =
        {
            RoundPhase.Lobby, RoundPhase.Round1Easy, RoundPhase.RoleSplit, RoundPhase.Round2Medium,
            RoundPhase.Round3Hard, RoundPhase.Reunion, RoundPhase.Trader, RoundPhase.BossVestibule,
            RoundPhase.Round4Boss, RoundPhase.Victory,
        };

        /// <summary>Victory and Defeat end the run.</summary>
        public static bool IsTerminal(RoundPhase phase) => phase == RoundPhase.Victory || phase == RoundPhase.Defeat;

        /// <summary>The next phase on the happy path. Terminal phases restart at <see cref="RoundPhase.Lobby"/>.</summary>
        public static RoundPhase Next(RoundPhase phase)
        {
            if (IsTerminal(phase)) return RoundPhase.Lobby;
            int i = System.Array.IndexOf(Order, phase);
            return Order[i + 1];
        }

        /// <summary>True if the director may go from <paramref name="from"/> to <paramref name="to"/>.</summary>
        public static bool CanTransition(RoundPhase from, RoundPhase to)
        {
            if (from == to) return false;
            if (to == RoundPhase.Defeat) return !IsTerminal(from);
            if (from == RoundPhase.Lobby && to == RoundPhase.RoleSplit) return true; // opening round skipped
            return Next(from) == to;
        }

        /// <summary>Phases where the two players are kept apart by the gates.</summary>
        public static bool IsSeparated(RoundPhase phase) => phase == RoundPhase.Round2Medium || phase == RoundPhase.Round3Hard;

        /// <summary>Phases where a death downs the player instead of ending the run.</summary>
        public static bool AllowsRevive(RoundPhase phase) => phase == RoundPhase.Round4Boss;
    }
}
