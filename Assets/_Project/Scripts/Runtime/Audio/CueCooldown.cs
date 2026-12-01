using System.Collections.Generic;

namespace LastDescent.Audio
{
    /// <summary>Pure per-key cooldown bookkeeping (key = cue).</summary>
    public sealed class CueCooldown
    {
        private readonly Dictionary<object, float> _lastPlay = new();

        /// <summary>True (and records <paramref name="now"/>) if <paramref name="key"/> is off cooldown.</summary>
        public bool TryConsume(object key, float now, float cooldown)
        {
            if (key == null) return false;
            if (cooldown > 0f && _lastPlay.TryGetValue(key, out float last) && now - last < cooldown) return false;
            _lastPlay[key] = now;
            return true;
        }

        /// <summary>Forget all timestamps.</summary>
        public void Clear() => _lastPlay.Clear();
    }
}
