using LastDescent.Core;
using PrimeTween;
using UnityEngine;

namespace LastDescent.Audio
{
    /// <summary>
    /// Crossfades music on <see cref="GameEvents.PhaseChanged"/> using <see cref="MusicPhaseMap"/>.
    /// Two looping AudioSources swap roles on each change. Missing clips fade to silence.
    /// </summary>
    public class MusicDirector : MonoBehaviour
    {
        [SerializeField] private MusicLibrary _library;
        [SerializeField] private AudioSource _sourceA;
        [SerializeField] private AudioSource _sourceB;

        private AudioSource _active;
        private Tween _fadeIn, _fadeOut;

        /// <summary>Mood currently playing.</summary>
        public MusicTrack Current { get; private set; } = MusicTrack.None;

        private void Awake()
        {
            if (!_sourceA) _sourceA = CreateSource("Music A");
            if (!_sourceB) _sourceB = CreateSource("Music B");
            _active = _sourceA;
        }

        // Menu (no run phase yet): the lobby music. A scene that already picked a track (MAYA TEMPLE) keeps it.
        private void Start()
        {
            if (Current == MusicTrack.None) PlayTrack(MusicTrack.Lobby);
        }

        private void OnEnable() => GameEvents.PhaseChanged += OnPhaseChanged;
        private void OnDisable() => GameEvents.PhaseChanged -= OnPhaseChanged;

        private void OnPhaseChanged(RoundPhase previous, RoundPhase current) => PlayTrack(MusicPhaseMap.TrackFor(current));

        /// <summary>Crossfade to <paramref name="track"/> (no-op if already playing).</summary>
        public void PlayTrack(MusicTrack track)
        {
            if (track == Current) return;
            Current = track;

            AudioClip clip = null; float volume = 0.7f; float fade = 1.5f;
            if (_library)
            {
                fade = _library.CrossfadeSeconds;
                if (_library.TryGet(track, out var e)) { clip = e.Clip; volume = e.Volume > 0f ? e.Volume : volume; }
            }

            var from = _active;
            var to = _active == _sourceA ? _sourceB : _sourceA;
            _active = to;

            _fadeIn.Stop();
            _fadeOut.Stop();
            if (from.isPlaying)
            {
                float startOut = from.volume;
                _fadeOut = Tween.Custom(startOut, 0f, Mathf.Max(0.01f, fade), v => from.volume = v, useUnscaledTime: true)
                    .OnComplete(from, s => s.Stop(), warnIfTargetDestroyed: false);
            }

            if (!clip) return;
            to.clip = clip;
            to.volume = 0f;
            to.Play();
            _fadeIn = Tween.Custom(0f, volume * PlayerOptions.Music, Mathf.Max(0.01f, fade), v => to.volume = v, useUnscaledTime: true);
        }

        private AudioSource CreateSource(string sourceName)
        {
            var go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            return src;
        }
    }
}
