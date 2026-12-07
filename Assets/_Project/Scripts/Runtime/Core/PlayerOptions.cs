using System;
using UnityEngine;

namespace LastDescent.Core
{
    /// <summary>
    /// Player options that runtime and HUD code read (camera shake, motion/flash comfort, text and HUD size, audio).
    /// The Settings screen's <c>GameSettings</c> lives outside the runtime assemblies, so it pushes its values here at
    /// boot and on APPLY, then calls <see cref="RaiseChanged"/>. The defaults leave the game unchanged.
    /// </summary>
    public static class PlayerOptions
    {
        /// <summary>Camera shake multiplier, 0 (no shake) .. 1.</summary>
        public static float ShakeScale = 1f;
        /// <summary>Reduce motion: no hit-stop, the flashiest pixelfx dimmed, hit flashes softened.</summary>
        public static bool ReduceMotion;
        /// <summary>Text size multiplier (1 = the kit size).</summary>
        public static float TextScale = 1f;
        /// <summary>HUD scale, 0.5 .. 1.</summary>
        public static float HudScale = 1f;
        /// <summary>Music volume multiplier, 0 .. 1.</summary>
        public static float Music = 1f;
        /// <summary>Sound effect volume multiplier, 0 .. 1.</summary>
        public static float Sfx = 1f;

        /// <summary>Strength of white/colour hit flashes: 1 normally, lower with <see cref="ReduceMotion"/>.</summary>
        public static float FlashStrength => ReduceMotion ? 0.35f : 1f;

        /// <summary>Raised by <see cref="RaiseChanged"/> after the options were updated.</summary>
        public static event Action Changed;

        /// <summary>Tell listeners (HUD, text labels) that the options changed.</summary>
        public static void RaiseChanged() => Changed?.Invoke();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Changed = null;
    }
}
