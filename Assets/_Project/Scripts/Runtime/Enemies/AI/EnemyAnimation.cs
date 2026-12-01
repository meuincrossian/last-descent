using UnityEngine;

namespace LastDescent.Enemies
{
    /// <summary>Actions the art pack animates (state names are "Action_Direction").</summary>
    public enum EnemyAnim { Idle, Move, Attack, Hit, Death }

    /// <summary>Four facing directions used by the art pack.</summary>
    public enum FacingDirection { Front, Back, Left, Right }

    /// <summary>Maps actions and facings to the pack's Animator state names (pure, testable).</summary>
    public static class EnemyAnimNames
    {
        /// <summary>Facing from a direction vector (down = Front, up = Back).</summary>
        public static FacingDirection Facing(Vector2 dir)
        {
            if (dir.sqrMagnitude < 0.0001f) return FacingDirection.Front;
            if (Mathf.Abs(dir.x) > Mathf.Abs(dir.y)) return dir.x < 0f ? FacingDirection.Left : FacingDirection.Right;
            return dir.y > 0f ? FacingDirection.Back : FacingDirection.Front;
        }

        /// <summary>State name, e.g. "Move_Left".</summary>
        public static string State(EnemyAnim action, FacingDirection facing) => $"{action}_{facing}";
    }

    /// <summary>
    /// Plays the pack's states with <see cref="Animator.Play(int,int,float)"/> (the controllers have no
    /// parameters or transitions). Runs on the server; NetworkAnimator replicates the state.
    /// </summary>
    public sealed class EnemyAnimationDriver
    {
        private readonly Animator _animator;
        private int _currentHash;

        /// <summary>Wrap an animator (may be null).</summary>
        public EnemyAnimationDriver(Animator animator) => _animator = animator;

        /// <summary>Play <paramref name="action"/> facing <paramref name="dir"/>. Same state is not restarted unless asked.</summary>
        public void Play(EnemyAnim action, Vector2 dir, bool restart = false)
        {
            if (!_animator || !_animator.isActiveAndEnabled) return;
            int hash = Animator.StringToHash(EnemyAnimNames.State(action, EnemyAnimNames.Facing(dir)));
            if (hash == _currentHash && !restart) return;
            if (!_animator.HasState(0, hash)) return;
            _animator.Play(hash, 0, 0f);
            _currentHash = hash;
        }
    }
}
