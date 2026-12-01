using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastDescent.Audio
{
    /// <summary>One looping clip per <see cref="MusicTrack"/> (empty until music is added).</summary>
    [CreateAssetMenu(menuName = "LastDescent/Audio/Music Library", fileName = "MusicLibrary")]
    public class MusicLibrary : ScriptableObject
    {
        /// <summary>One mapping row.</summary>
        [Serializable]
        public struct Entry
        {
            /// <summary>Mood.</summary>
            public MusicTrack Track;
            /// <summary>Looping clip (may be null).</summary>
            public AudioClip Clip;
            /// <summary>Playback volume.</summary>
            [Range(0f, 1f)] public float Volume;
        }

        [SerializeField] private List<Entry> _entries = new();
        [SerializeField, Min(0f)] private float _crossfadeSeconds = 1.5f;

        /// <summary>All rows (editor builder).</summary>
        public List<Entry> Entries => _entries;
        /// <summary>Crossfade length.</summary>
        public float CrossfadeSeconds => _crossfadeSeconds;

        /// <summary>The row for <paramref name="track"/>; false if missing.</summary>
        public bool TryGet(MusicTrack track, out Entry entry)
        {
            foreach (var e in _entries) if (e.Track == track) { entry = e; return true; }
            entry = default;
            return false;
        }
    }
}
