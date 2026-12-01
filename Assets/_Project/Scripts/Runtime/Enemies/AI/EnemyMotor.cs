using UnityEngine;
using UnityEngine.AI;

namespace LastDescent.Enemies
{
    /// <summary>
    /// Moves a Dynamic <see cref="Rigidbody2D"/> along a <see cref="NavMeshAgent"/> path.
    /// The agent only plans (updatePosition/Rotation/UpAxis = false); the body moves by steering
    /// its <c>linearVelocity</c> toward the desired velocity with a finite acceleration, so
    /// knockback impulses (Health → AddForce) slide visibly before the enemy recovers.
    /// Without a baked NavMesh it falls back to walking straight at the destination.
    /// </summary>
    public sealed class EnemyMotor
    {
        private const float RepathDistanceSqr = 0.25f;
        private const float ArriveDistance = 0.05f;

        private readonly Rigidbody2D _body;
        private readonly NavMeshAgent _agent;
        private Vector2 _destination;
        private Vector2 _lastPathDestination = new(float.MaxValue, float.MaxValue);
        private bool _hasDestination;
        private bool _free;
        private float _speed;

        /// <summary>Steering acceleration (units/s²).</summary>
        public float Acceleration { get; set; } = 25f;
        /// <summary>Current body velocity.</summary>
        public Vector2 Velocity => _body ? _body.linearVelocity : Vector2.zero;

        /// <summary>Create a motor for a body and an optional agent.</summary>
        public EnemyMotor(Rigidbody2D body, NavMeshAgent agent)
        {
            _body = body;
            _agent = agent;
            if (!_agent) return;
            _agent.updatePosition = false;
            _agent.updateRotation = false;
            _agent.updateUpAxis = false;
        }

        private bool AgentUsable => _agent && _agent.enabled && _agent.isOnNavMesh;

        /// <summary>Snap the agent onto the body (call after spawning).</summary>
        public void Warp(Vector2 position)
        {
            if (_agent && _agent.enabled) _agent.Warp(position);
        }

        /// <summary>Walk toward <paramref name="destination"/> at <paramref name="speed"/>.</summary>
        public void MoveTo(Vector2 destination, float speed)
        {
            _destination = destination;
            _speed = speed;
            _hasDestination = true;
            _free = false;
        }

        /// <summary>Brake to a stop.</summary>
        public void Stop()
        {
            _hasDestination = false;
            _free = false;
            if (AgentUsable && _agent.hasPath) _agent.ResetPath();
            _lastPathDestination = new Vector2(float.MaxValue, float.MaxValue);
        }

        /// <summary>Stop steering entirely; physics (knockback, damping) moves the body.</summary>
        public void Release()
        {
            Stop();
            _free = true;
        }

        /// <summary>Apply steering. Call from FixedUpdate.</summary>
        public void FixedTick(float dt, float speedMultiplier)
        {
            if (!_body || _free) return;
            Vector2 desired = Vector2.zero;
            if (_hasDestination && speedMultiplier > 0f)
                desired = SteerDirection() * (_speed * speedMultiplier);
            _body.linearVelocity = Vector2.MoveTowards(_body.linearVelocity, desired, Acceleration * dt);
        }

        private Vector2 SteerDirection()
        {
            Vector2 pos = _body.position;
            if (AgentUsable)
            {
                _agent.nextPosition = new Vector3(pos.x, pos.y, 0f);
                bool moved = (_destination - _lastPathDestination).sqrMagnitude > RepathDistanceSqr;
                if (moved || (!_agent.hasPath && !_agent.pathPending))
                {
                    _agent.SetDestination(new Vector3(_destination.x, _destination.y, 0f));
                    _lastPathDestination = _destination;
                }
                if (_agent.hasPath)
                {
                    Vector2 toCorner = (Vector2)_agent.steeringTarget - pos;
                    if (toCorner.sqrMagnitude > ArriveDistance * ArriveDistance) return toCorner.normalized;
                }
            }
            Vector2 to = _destination - pos;
            return to.sqrMagnitude > ArriveDistance * ArriveDistance ? to.normalized : Vector2.zero;
        }
    }
}
