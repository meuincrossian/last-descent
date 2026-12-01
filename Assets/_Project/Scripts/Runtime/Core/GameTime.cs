using System.Collections;
using UnityEngine;

namespace LastDescent.Core
{
    /// <summary>
    /// Local time-scale effects (hit-stop). Purely cosmetic: in online play each machine
    /// freezes only its own view for a few frames; the server tick is unaffected because NGO
    /// runs on real time. Call from presentation code only.
    /// </summary>
    public class GameTime : SceneSingleton<GameTime>
    {
        [SerializeField, Range(0f, 1f)] private float _hitStopScale = 0.05f;
        private float _stopUntil;
        private Coroutine _routine;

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
            Time.timeScale = _hitStopScale;
            while (Time.unscaledTime < _stopUntil) yield return null;
            Time.timeScale = 1f;
            _routine = null;
        }

        /// <inheritdoc/>
        protected override void OnDestroy()
        {
            Time.timeScale = 1f;
            base.OnDestroy();
        }
    }
}
