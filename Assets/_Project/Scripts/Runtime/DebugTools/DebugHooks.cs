using System;
using LastDescent.Core;

namespace LastDescent.DebugTools
{
    /// <summary>
    /// Optional hooks other features assign so the debug overlay can drive them without referencing their types.
    /// Example (Flow, server side): <c>DebugHooks.SkipToPhase = phase => ServerSkipTo(phase);</c>
    /// Clear them in OnDestroy.
    /// </summary>
    public static class DebugHooks
    {
        /// <summary>Server: jump the run to a phase. Null when Flow has not registered one.</summary>
        public static Action<RoundPhase> SkipToPhase;
        /// <summary>Server: extra "kill all enemies" (e.g. also clear spawn pillars). Optional.</summary>
        public static Action KillAllEnemies;
    }
}
