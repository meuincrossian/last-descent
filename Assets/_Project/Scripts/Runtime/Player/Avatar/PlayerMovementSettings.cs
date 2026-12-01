using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>Tunable movement and dodge-roll numbers for a player.</summary>
    [CreateAssetMenu(menuName = "LastDescent/Player/Movement Settings", fileName = "PlayerMovement")]
    public class PlayerMovementSettings : ScriptableObject
    {
        [SerializeField, Min(0f)] private float _moveSpeed = 5.5f;
        [Tooltip("Units/s² used to reach the target velocity (also how fast knockback fades).")]
        [SerializeField, Min(1f)] private float _acceleration = 60f;

        [Header("Dodge roll (Shift)")]
        [SerializeField, Min(0f)] private float _dodgeSpeed = 13f;
        [SerializeField, Min(0.05f)] private float _dodgeDuration = 0.22f;
        [SerializeField, Min(0f)] private float _dodgeCooldown = 0.8f;
        [Tooltip("Invulnerable seconds from the start of the roll.")]
        [SerializeField, Min(0f)] private float _dodgeIFrames = 0.3f;

        /// <summary>Walk speed in units/s.</summary>
        public float MoveSpeed => _moveSpeed;
        /// <summary>Acceleration toward the target velocity.</summary>
        public float Acceleration => _acceleration;
        /// <summary>Roll speed.</summary>
        public float DodgeSpeed => _dodgeSpeed;
        /// <summary>Roll length in seconds.</summary>
        public float DodgeDuration => _dodgeDuration;
        /// <summary>Seconds between rolls (from roll start).</summary>
        public float DodgeCooldown => _dodgeCooldown;
        /// <summary>Invulnerability window.</summary>
        public float DodgeIFrames => _dodgeIFrames;
    }
}
