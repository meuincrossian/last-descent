using System.Collections.Generic;

namespace LastDescent.CameraSystem
{
    /// <summary>
    /// Pure bookkeeping for overlapping confiner zones: the most recently entered zone the
    /// player is still inside wins. Leaving every zone keeps the last one (never unconfined).
    /// </summary>
    public sealed class ConfinerZoneTracker<T> where T : class
    {
        private readonly List<T> _inside = new();

        /// <summary>Zone the camera should use, or null before the first one.</summary>
        public T Current { get; private set; }

        /// <summary>Player entered <paramref name="zone"/>. Returns true if <see cref="Current"/> changed.</summary>
        public bool Enter(T zone)
        {
            if (zone == null) return false;
            _inside.Remove(zone);
            _inside.Add(zone);
            return SetCurrent(zone);
        }

        /// <summary>Player left <paramref name="zone"/>. Returns true if <see cref="Current"/> changed.</summary>
        public bool Exit(T zone)
        {
            if (zone == null || !_inside.Remove(zone)) return false;
            return _inside.Count > 0 && SetCurrent(_inside[^1]);
        }

        /// <summary>Forget everything and start inside <paramref name="zone"/> (spawn, teleport).</summary>
        public bool Reset(T zone)
        {
            _inside.Clear();
            if (zone != null) _inside.Add(zone);
            return SetCurrent(zone);
        }

        private bool SetCurrent(T zone)
        {
            if (ReferenceEquals(Current, zone)) return false;
            Current = zone;
            return true;
        }
    }
}
