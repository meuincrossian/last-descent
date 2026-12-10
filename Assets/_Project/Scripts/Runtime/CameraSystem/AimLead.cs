using UnityEngine;

namespace LastDescent.CameraSystem
{
    /// <summary>Pure rule for where the camera's "aim lead" point should go.</summary>
    public static class AimLead
    {
        /// <summary>
        /// Lead direction (unit or zero): the move intent if the stick/keys are held,
        /// otherwise the body velocity if it is moving, otherwise zero (re-centre on the player).
        /// </summary>
        public static Vector2 Direction(Vector2 moveIntent, Vector2 velocity, float moveDeadZone = 0.1f, float minSpeed = 0.5f)
        {
            if (moveIntent.sqrMagnitude > moveDeadZone * moveDeadZone) return moveIntent.normalized;
            if (velocity.sqrMagnitude > minSpeed * minSpeed) return velocity.normalized;
            return Vector2.zero;
        }
    }
}
