using LastDescent.Core;
using UnityEngine;
using UnityEngine.AI;

namespace LastDescent.Bot
{
    /// <summary>
    /// Turns "go to this point" into a movement vector. Uses <see cref="NavMesh.CalculatePath"/> on the baked
    /// 2D navmesh (NavMeshPlus, XY plane) when there is one; otherwise steers straight at the goal and
    /// bends around walls with circle-cast whiskers.
    /// </summary>
    public class BotNavigator
    {
        private const float RepathInterval = 0.5f;
        private const float RepathTargetMove = 1f;
        private const float CornerReached = 0.3f;
        private static readonly float[] WhiskerAngles = { 0f, 35f, -35f, 70f, -70f, 110f, -110f };

        private readonly BotSettings _s;
        private readonly NavMeshPath _path = new();
        private Vector3[] _corners = new Vector3[0];
        private int _corner;
        private Vector2 _pathTarget;
        private float _pathTime = float.NegativeInfinity;
        private bool _hasPath;

        /// <summary>Create with settings.</summary>
        public BotNavigator(BotSettings settings) => _s = settings;

        /// <summary>Movement (length 0..1) from <paramref name="from"/> toward <paramref name="goal"/>; zero inside <paramref name="stopDistance"/>.</summary>
        public Vector2 SteerTo(Vector2 from, Vector2 goal, float stopDistance, float now)
        {
            if ((goal - from).sqrMagnitude <= stopDistance * stopDistance) return Vector2.zero;

            if (now - _pathTime > RepathInterval || (goal - _pathTarget).sqrMagnitude > RepathTargetMove * RepathTargetMove)
                Repath(from, goal, now);

            Vector2 waypoint = goal;
            if (_hasPath)
            {
                while (_corner < _corners.Length - 1 && ((Vector2)_corners[_corner] - from).sqrMagnitude < CornerReached * CornerReached)
                    _corner++;
                waypoint = _corners[Mathf.Clamp(_corner, 0, _corners.Length - 1)];
            }
            return Avoid(from, (waypoint - from).normalized);
        }

        /// <summary>Movement directly away from <paramref name="threat"/>, bent around walls.</summary>
        public Vector2 SteerAway(Vector2 from, Vector2 threat)
        {
            Vector2 dir = from - threat;
            if (dir.sqrMagnitude < 1e-4f) dir = Vector2.right;
            return Avoid(from, dir.normalized);
        }

        /// <summary>Free-direction move with wall avoidance (strafing, dodging).</summary>
        public Vector2 SteerDirection(Vector2 from, Vector2 direction) =>
            direction.sqrMagnitude < 1e-4f ? Vector2.zero : Avoid(from, direction.normalized);

        private void Repath(Vector2 from, Vector2 goal, float now)
        {
            _pathTime = now;
            _pathTarget = goal;
            _hasPath = false;
            if (!NavMesh.SamplePosition(from, out var a, 1.5f, NavMesh.AllAreas)) return;
            if (!NavMesh.SamplePosition(goal, out var b, 2f, NavMesh.AllAreas)) return;
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, _path)) return;
            if (_path.status == NavMeshPathStatus.PathInvalid || _path.corners.Length == 0) return;
            _corners = _path.corners;
            _corner = _corners.Length > 1 ? 1 : 0;
            _hasPath = true;
        }

        private Vector2 Avoid(Vector2 from, Vector2 dir)
        {
            int mask = Layers.MovementBlockers;
            foreach (float angle in WhiskerAngles)
            {
                Vector2 d = Rotate(dir, angle);
                if (!Physics2D.CircleCast(from, _s.BodyRadius, d, _s.AvoidDistance, mask)) return d;
            }
            return dir; // boxed in: push on and let physics slide
        }

        private static Vector2 Rotate(Vector2 v, float degrees)
        {
            float r = degrees * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }
    }
}
