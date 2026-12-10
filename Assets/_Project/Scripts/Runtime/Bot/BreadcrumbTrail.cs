using System.Collections.Generic;
using UnityEngine;

namespace LastDescent.Bot
{
    /// <summary>
    /// Records where the partner has been so the bot can walk the same path a few seconds behind
    /// (the prototype's bot "runs after ~3 seconds"). Pure C#; time is passed in.
    /// </summary>
    public class BreadcrumbTrail
    {
        private readonly Queue<(float time, Vector2 pos)> _points = new();
        private readonly float _interval;
        private readonly float _keepSeconds;
        private float _lastTime = float.NegativeInfinity;

        /// <summary>Number of stored points.</summary>
        public int Count => _points.Count;

        /// <summary>Record a point every <paramref name="interval"/> s and keep <paramref name="keepSeconds"/> of history.</summary>
        public BreadcrumbTrail(float interval, float keepSeconds)
        {
            _interval = Mathf.Max(0.01f, interval);
            _keepSeconds = Mathf.Max(_interval, keepSeconds);
        }

        /// <summary>Add the partner position at <paramref name="time"/> (ignored if called sooner than the interval).</summary>
        public void Record(float time, Vector2 position)
        {
            if (time - _lastTime < _interval) return;
            _lastTime = time;
            _points.Enqueue((time, position));
            while (_points.Count > 0 && time - _points.Peek().time > _keepSeconds) _points.Dequeue();
        }

        /// <summary>
        /// The oldest stored point that is at most <paramref name="delay"/> seconds old — i.e. where the partner was
        /// about <paramref name="delay"/> seconds ago. Falls back to <paramref name="fallback"/> when empty.
        /// </summary>
        public Vector2 PositionAgo(float now, float delay, Vector2 fallback)
        {
            foreach (var p in _points)
                if (now - p.time <= delay) return p.pos;
            return fallback;
        }

        /// <summary>Forget everything (teleports, scene reload).</summary>
        public void Clear()
        {
            _points.Clear();
            _lastTime = float.NegativeInfinity;
        }
    }
}
