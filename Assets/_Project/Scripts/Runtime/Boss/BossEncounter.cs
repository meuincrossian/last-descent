using System;
using UnityEngine;

namespace LastDescent.Boss
{
    /// <summary>
    /// Static hooks between the Guardian fight and the rest of the game.
    /// Flow calls <see cref="Request"/> (server) to start the fight and listens to <see cref="Defeated"/>
    /// (server) to spawn Shard 4. Camera/UI/audio listen to the presentation events, which are raised on every machine.
    /// </summary>
    public static class BossEncounter
    {
        /// <summary>Server: someone asked the fight to start. The Guardian listens.</summary>
        public static event Action Requested;
        /// <summary>Every machine: intro began. Args: focus point (boss position), intro length in seconds.
        /// The camera can frame the boss for that long.</summary>
        public static event Action<Vector2, float> IntroStarted;
        /// <summary>Every machine: the intro ended and the boss starts attacking.</summary>
        public static event Action Started;
        /// <summary>Every machine: the boss entered a new phase (2 = below the phase-2 HP threshold).</summary>
        public static event Action<int> PhaseChanged;
        /// <summary>Every machine: the boss soft-enraged.</summary>
        public static event Action Enraged;
        /// <summary>Every machine: HP reached 0, the death sequence begins. Arg: boss position.</summary>
        public static event Action<Vector2> DeathStarted;
        /// <summary>Server only: the death sequence finished; spawn the reward here. Arg: death position.</summary>
        public static event Action<Vector2> Defeated;

        /// <summary>True between <see cref="Request"/> being honoured and the boss dying (server view).</summary>
        public static bool IsActive { get; internal set; }

        /// <summary>Server: start the boss fight (ignored if already running or no Guardian listens).</summary>
        public static void Request() => Requested?.Invoke();

        internal static void RaiseIntroStarted(Vector2 focus, float seconds) => IntroStarted?.Invoke(focus, seconds);
        internal static void RaiseStarted() => Started?.Invoke();
        internal static void RaisePhaseChanged(int phase) => PhaseChanged?.Invoke(phase);
        internal static void RaiseEnraged() => Enraged?.Invoke();
        internal static void RaiseDeathStarted(Vector2 position) => DeathStarted?.Invoke(position);
        internal static void RaiseDefeated(Vector2 position) => Defeated?.Invoke(position);

        /// <summary>Drop every listener (scene unload, tests).</summary>
        public static void ClearAll()
        {
            Requested = null; IntroStarted = null; Started = null; PhaseChanged = null;
            Enraged = null; DeathStarted = null; Defeated = null; IsActive = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => ClearAll();
    }
}
