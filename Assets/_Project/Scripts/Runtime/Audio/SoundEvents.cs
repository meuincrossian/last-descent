using System;
using UnityEngine;

namespace LastDescent.Audio
{
    /// <summary>
    /// Static entry points for sound effects. Any feature can call these; the scene's
    /// <see cref="AudioService"/> plays them (nothing happens without one, or while cues have no clips).
    /// Sounds are local presentation: call them on every machine that should hear them.
    /// </summary>
    public static class SoundEvents
    {
        /// <summary>Raised by <see cref="Play(SoundId, Vector2)"/>. Args: id, world position.</summary>
        public static event Action<SoundId, Vector2> IdRequested;
        /// <summary>Raised by <see cref="Play(SoundCue, Vector2)"/>. Args: cue, world position.</summary>
        public static event Action<SoundCue, Vector2> CueRequested;

        /// <summary>Play the cue mapped to <paramref name="id"/> at a world position.</summary>
        public static void Play(SoundId id, Vector2 position)
        {
            if (id != SoundId.None) IdRequested?.Invoke(id, position);
        }

        /// <summary>Play a specific cue at a world position.</summary>
        public static void Play(SoundCue cue, Vector2 position)
        {
            if (cue) CueRequested?.Invoke(cue, position);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { IdRequested = null; CueRequested = null; }
    }
}
