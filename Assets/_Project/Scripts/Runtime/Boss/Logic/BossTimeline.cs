using System.Collections.Generic;

namespace LastDescent.Boss
{
    /// <summary>Fight milestones on the boss clock.</summary>
    public enum BossCue : byte
    {
        /// <summary>10 s: pylons start sending a few small enemies.</summary>
        FirstSpawns = 0,
        /// <summary>30 s: more enemies and extra armor per standing pylon.</summary>
        Escalation = 1,
        /// <summary>Soft enrage: the boss gets faster.</summary>
        Enrage = 2,
    }

    /// <summary>
    /// Fires each <see cref="BossCue"/> once when the fight clock passes its time.
    /// Pure C# (the Guardian feeds it delta time) so the 10 s / 30 s rules are unit-testable.
    /// </summary>
    public sealed class BossTimeline
    {
        private readonly List<(float time, BossCue cue)> _cues = new();
        private readonly List<BossCue> _fired = new();
        private int _next;

        /// <summary>Seconds since the fight started.</summary>
        public float Elapsed { get; private set; }

        /// <summary>Build a timeline. Cues with a negative or infinite time are skipped.</summary>
        public BossTimeline(float firstSpawns, float escalation, float enrage = float.PositiveInfinity)
        {
            Add(firstSpawns, BossCue.FirstSpawns);
            Add(escalation, BossCue.Escalation);
            Add(enrage, BossCue.Enrage);
            _cues.Sort((a, b) => a.time.CompareTo(b.time));
        }

        /// <summary>True once <paramref name="cue"/> has fired.</summary>
        public bool HasFired(BossCue cue)
        {
            for (int i = 0; i < _next; i++) if (_cues[i].cue == cue) return true;
            return false;
        }

        /// <summary>Advance the clock and return the cues that fired during this step, in time order.
        /// The returned list is reused by the next call.</summary>
        public IReadOnlyList<BossCue> Advance(float dt)
        {
            _fired.Clear();
            if (dt > 0f) Elapsed += dt;
            while (_next < _cues.Count && Elapsed >= _cues[_next].time)
            {
                _fired.Add(_cues[_next].cue);
                _next++;
            }
            return _fired;
        }

        /// <summary>Back to 0 s with no cue fired.</summary>
        public void Reset()
        {
            Elapsed = 0f;
            _next = 0;
            _fired.Clear();
        }

        private void Add(float time, BossCue cue)
        {
            if (time >= 0f && !float.IsInfinity(time) && !float.IsNaN(time)) _cues.Add((time, cue));
        }
    }
}
