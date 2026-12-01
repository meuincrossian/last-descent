using System;
using UnityEngine;

namespace LastDescent.Flow
{
    /// <summary>
    /// Server-side hand-off between the run flow and the boss fight (owned by the Boss feature).
    /// Flow raises <see cref="Requested"/> once both players are inside the boss room and the gate is shut;
    /// the Guardian calls <see cref="ReportDefeated"/> where it fell. Raising
    /// <c>GameEvents.RunEnded(true)</c> during Round4Boss is accepted as a fallback, but prefer this call
    /// so the Ancient Seal cinematic plays before Victory.
    /// </summary>
    public static class BossEncounter
    {
        /// <summary>Server: start the boss fight. Arg: boss spawn point.</summary>
        public static event Action<Vector2> Requested;
        /// <summary>Server: the boss is dead. Arg: where it fell (Shard IV drops there).</summary>
        public static event Action<Vector2> Defeated;
        /// <summary>True between Requested and Defeated.</summary>
        public static bool IsActive { get; private set; }

        /// <summary>Flow only: ask the boss to start.</summary>
        public static void RaiseRequested(Vector2 spawnPoint)
        {
            IsActive = true;
            Requested?.Invoke(spawnPoint);
        }

        /// <summary>Boss: call once on the server when the Guardian dies.</summary>
        public static void ReportDefeated(Vector2 where)
        {
            if (!IsActive) return;
            IsActive = false;
            Defeated?.Invoke(where);
        }

        /// <summary>Flow only: the run ended or restarts; forget an unfinished fight (listeners are kept).</summary>
        public static void Cancel() => IsActive = false;

        /// <summary>Scene unload / tests.</summary>
        public static void Reset() { IsActive = false; Requested = null; Defeated = null; }
    }
}
