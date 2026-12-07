using System.Collections.Generic;
using LastDescent.Core;
using UnityEngine;

namespace LastDescent.Audio
{
    /// <summary>
    /// Plays <see cref="SoundCue"/>s from a pool of AudioSources. Listens to <see cref="SoundEvents"/>
    /// and a few <see cref="GameEvents"/> (shard collected). One per scene.
    /// </summary>
    public class AudioService : SceneSingleton<AudioService>
    {
        [SerializeField] private SoundLibrary _library;
        [SerializeField, Min(1)] private int _initialSources = 12;
        [SerializeField, Min(1)] private int _maxSources = 32;

        private readonly List<AudioSource> _sources = new();
        private readonly CueCooldown _cooldown = new();
        private int _next;

        /// <inheritdoc/>
        protected override void Awake()
        {
            base.Awake();
            for (int i = 0; i < _initialSources; i++) CreateSource();
        }

        private void OnEnable()
        {
            SoundEvents.IdRequested += OnIdRequested;
            SoundEvents.CueRequested += OnCueRequested;
            GameEvents.ShardCollected += OnShardCollected;
        }

        private void OnDisable()
        {
            SoundEvents.IdRequested -= OnIdRequested;
            SoundEvents.CueRequested -= OnCueRequested;
            GameEvents.ShardCollected -= OnShardCollected;
        }

        /// <summary>Play the cue for <paramref name="id"/>. Returns the source used, or null.</summary>
        public AudioSource Play(SoundId id, Vector2 position) => _library ? Play(_library.Get(id), position) : null;

        /// <summary>Play <paramref name="cue"/> at a world position. Returns the source used, or null.</summary>
        public AudioSource Play(SoundCue cue, Vector2 position)
        {
            if (!cue || !cue.HasClips) return null;
            if (!_cooldown.TryConsume(cue, Time.unscaledTime, cue.Cooldown)) return null;
            var clip = cue.PickClip();
            if (!clip) return null;

            var src = TakeSource();
            src.transform.position = new Vector3(position.x, position.y, 0f);
            src.clip = clip;
            src.volume = cue.PickVolume() * PlayerOptions.Sfx;
            src.pitch = cue.PickPitch();
            src.spatialBlend = cue.Spatial ? 1f : 0f;
            src.minDistance = cue.MinDistance;
            src.maxDistance = cue.MaxDistance;
            src.outputAudioMixerGroup = cue.Output;
            src.Play();
            return src;
        }

        private void OnIdRequested(SoundId id, Vector2 position) => Play(id, position);
        private void OnCueRequested(SoundCue cue, Vector2 position) => Play(cue, position);

        private void OnShardCollected(int index, int total)
        {
            var listener = Camera.main ? (Vector2)Camera.main.transform.position : Vector2.zero;
            Play(SoundId.ShardCollect, listener);
        }

        private AudioSource TakeSource()
        {
            foreach (var s in _sources) if (!s.isPlaying) return s;
            if (_sources.Count < _maxSources) return CreateSource();
            var stolen = _sources[_next];
            _next = (_next + 1) % _sources.Count;
            stolen.Stop();
            return stolen;
        }

        private AudioSource CreateSource()
        {
            var go = new GameObject($"SFX {_sources.Count}");
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.dopplerLevel = 0f;
            _sources.Add(src);
            return src;
        }
    }
}
