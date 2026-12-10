using UnityEngine;
using UnityEngine.Audio;

namespace LastDescent.Audio
{
    /// <summary>
    /// One sound moment (e.g. "hit"): a set of clip variations with random volume/pitch,
    /// optional 3D falloff and a cooldown so spammy events don't stack. Clips can be empty
    /// (then playing it is a silent no-op).
    /// </summary>
    [CreateAssetMenu(menuName = "LastDescent/Audio/Sound Cue", fileName = "SFX_New")]
    public class SoundCue : ScriptableObject
    {
        [SerializeField] private AudioClip[] _clips = new AudioClip[0];
        [SerializeField] private Vector2 _volume = new(0.9f, 1f);
        [SerializeField] private Vector2 _pitch = new(0.95f, 1.05f);
        [Tooltip("Positional (falls off with distance) or flat 2D.")]
        [SerializeField] private bool _spatial = true;
        [SerializeField, Min(0.1f)] private float _minDistance = 4f;
        [SerializeField, Min(0.1f)] private float _maxDistance = 22f;
        [Tooltip("Minimum seconds between two plays of this cue.")]
        [SerializeField, Min(0f)] private float _cooldown = 0.05f;
        [SerializeField] private AudioMixerGroup _output;

        /// <summary>True if there is at least one clip.</summary>
        public bool HasClips
        {
            get { foreach (var c in _clips) if (c) return true; return false; }
        }
        /// <summary>Positional sound.</summary>
        public bool Spatial => _spatial;
        /// <summary>3D min distance.</summary>
        public float MinDistance => _minDistance;
        /// <summary>3D max distance.</summary>
        public float MaxDistance => _maxDistance;
        /// <summary>Seconds between plays.</summary>
        public float Cooldown => _cooldown;
        /// <summary>Optional mixer group.</summary>
        public AudioMixerGroup Output => _output;

        /// <summary>A random non-null clip, or null.</summary>
        public AudioClip PickClip()
        {
            if (_clips == null || _clips.Length == 0) return null;
            for (int tries = 0; tries < 4; tries++)
            {
                var c = _clips[Random.Range(0, _clips.Length)];
                if (c) return c;
            }
            foreach (var c in _clips) if (c) return c;
            return null;
        }

        /// <summary>Random volume in range.</summary>
        public float PickVolume() => Random.Range(_volume.x, _volume.y);
        /// <summary>Random pitch in range.</summary>
        public float PickPitch() => Random.Range(_pitch.x, _pitch.y);
    }
}
