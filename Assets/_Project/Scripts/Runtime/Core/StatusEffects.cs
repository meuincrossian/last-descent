using UnityEngine;

namespace LastDescent.Core
{
    /// <summary>
    /// Slow and root on one entity. Movement code multiplies its speed by
    /// <see cref="SpeedMultiplier"/>. Applied on the server; movement of enemies is
    /// server-side so no sync is needed (players read it on the server too).
    /// </summary>
    [DisallowMultipleComponent]
    public class StatusEffects : MonoBehaviour
    {
        private float _slowUntil;
        private float _slowFactor = 1f;
        private float _rootUntil;
        private float _stunUntil;

        /// <summary>True while rooted (cannot move, can still attack).</summary>
        public bool IsRooted => Time.time < _rootUntil;
        /// <summary>True while slowed.</summary>
        public bool IsSlowed => Time.time < _slowUntil;
        /// <summary>True while stunned (cannot move or attack).</summary>
        public bool IsStunned => Time.time < _stunUntil;

        /// <summary>0 when rooted or stunned, the slow factor while slowed, otherwise 1.</summary>
        public float SpeedMultiplier => IsRooted || IsStunned ? 0f : IsSlowed ? _slowFactor : 1f;

        /// <summary>Slow to <paramref name="factor"/> (0.45 = 45% speed). The strongest active slow wins.</summary>
        public void ApplySlow(float factor, float duration)
        {
            factor = Mathf.Clamp01(factor);
            _slowFactor = IsSlowed ? Mathf.Min(_slowFactor, factor) : factor;
            _slowUntil = Mathf.Max(_slowUntil, Time.time + duration);
        }

        /// <summary>Root in place for <paramref name="duration"/> seconds (float.PositiveInfinity = until <see cref="Clear"/>).</summary>
        public void Root(float duration) => _rootUntil = Mathf.Max(_rootUntil, Time.time + duration);

        /// <summary>Stun for <paramref name="duration"/> seconds.</summary>
        public void Stun(float duration) => _stunUntil = Mathf.Max(_stunUntil, Time.time + duration);

        /// <summary>Remove every effect.</summary>
        public void Clear()
        {
            _slowUntil = _rootUntil = _stunUntil = 0f;
            _slowFactor = 1f;
        }
    }
}
