using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastDescent.Audio
{
    /// <summary>Maps <see cref="SoundId"/> to <see cref="SoundCue"/> assets.</summary>
    [CreateAssetMenu(menuName = "LastDescent/Audio/Sound Library", fileName = "SoundLibrary")]
    public class SoundLibrary : ScriptableObject
    {
        /// <summary>One mapping row.</summary>
        [Serializable]
        public struct Entry
        {
            /// <summary>Sound moment.</summary>
            public SoundId Id;
            /// <summary>Cue played for it.</summary>
            public SoundCue Cue;
        }

        [SerializeField] private List<Entry> _entries = new();

        /// <summary>All rows (editor builder).</summary>
        public List<Entry> Entries => _entries;

        /// <summary>The cue for <paramref name="id"/>, or null.</summary>
        public SoundCue Get(SoundId id)
        {
            foreach (var e in _entries) if (e.Id == id) return e.Cue;
            return null;
        }
    }
}
