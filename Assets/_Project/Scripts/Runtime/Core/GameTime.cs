using System.Collections;
using UnityEngine;

namespace LastDescent.Core
{
    /// <summary>
    /// Local time-scale effects (hit-stop). Purely cosmetic: in online play each machine
    /// freezes only its own view for a few frames; the server tick is unaffected because NGO
    /// runs on real time. Call from presentation code only.
    /// Also holds the gameplay pause (<see cref="SetPaused"/>) that the server syncs to every machine while a
    /// teammate reconnects; hit-stop never lifts it.
    /// </summary>
    public class GameTime : SceneSingleton<GameTime>
    {
        [SerializeField, Range(0f, 1f)] private float _hitStopScale = 0.05f;
        private float _stopUntil;
        private Coroutine _routine;
        private static bool s_paused;

        /// <summary>True while gameplay is paused (time scale 0) on this machine.</summary>
        public static bool IsPaused => s_paused;

        /// <summary>
        /// Pause or resume gameplay on this machine (Time.timeScale 0 / 1). NGO ticks and messages keep running on
        /// real time, so the network stays live. Call on every machine (PlayerSpawner syncs it with a NetworkVariable).
        /// </summary>
        public static void SetPaused(bool paused)
        {
            s_paused = paused;
            Time.timeScale = paused ? 0f : 1f;
        }

        /// <summary>Freeze for <paramref name="seconds"/> of real time. Overlapping calls extend it.</summary>
        public static void HitStop(float seconds)
        {
            if (!Instance || seconds <= 0f) return;
            Instance.StartStop(seconds);
        }

        private void StartStop(float seconds)
        {
            _stopUntil = Mathf.Max(_stopUntil, Time.unscaledTime + seconds);
            _routine ??= StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            Time.timeScale = s_paused ? 0f : _hitStopScale;
            while (Time.unscaledTime < _stopUntil) yield return null;
            Time.timeScale = s_paused ? 0f : 1f;
            _routine = null;
        }

        /// <inheritdoc/>
        protected override void OnDestroy()
        {
            s_paused = false;
            Time.timeScale = 1f;
            base.OnDestroy();
        }
    }
}
