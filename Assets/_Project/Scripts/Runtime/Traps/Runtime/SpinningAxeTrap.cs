using UnityEngine;

namespace LastDescent.Traps
{
    /// <summary>
    /// Rìu xoay — a double-headed axe spinning on a post; both heads hurt every enemy in their sweep.
    /// The arm is a kinematic body rotated from the shared clock; each head is a trigger with a relay.
    /// Stats: Damage per hit, Cooldown = seconds between hits on one target, Speed = degrees per second.
    /// </summary>
    public class SpinningAxeTrap : ContactTrap
    {
        [Tooltip("Rotating arm: kinematic Rigidbody2D; blade triggers are its children.")]
        [SerializeField] private Rigidbody2D _arm;

        /// <inheritdoc/>
        protected override void PhysicsStep(float dt)
        {
            if (_arm) _arm.MoveRotation(Mathf.Repeat(-Stats.Speed * Age, 360f));
        }

        /// <inheritdoc/>
        protected override void ServerTick(float dt)
        {
            var s = Stats;
            foreach (var h in Occupants) TryHit(h, s.Damage, s.Cooldown);
        }
    }
}
