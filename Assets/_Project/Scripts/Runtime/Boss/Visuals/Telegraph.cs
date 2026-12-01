using LastDescent.Core;
using UnityEngine;

namespace LastDescent.Boss
{
    /// <summary>
    /// Base of the red, pulsing danger markers shown during an attack windup. Purely cosmetic, pooled
    /// with <see cref="PoolRegistry"/>; returns itself to the pool when its time is up.
    /// </summary>
    public abstract class Telegraph : MonoBehaviour, IPooled
    {
        [SerializeField] private Color _color = new(0.9f, 0.08f, 0.12f, 1f);
        [Tooltip("Pulses per second of the outline.")]
        [SerializeField, Min(0f)] private float _pulseRate = 4f;
        [SerializeField, Range(0f, 1f)] private float _outlineAlphaMin = 0.35f;
        [SerializeField, Range(0f, 1f)] private float _outlineAlphaMax = 0.9f;
        [SerializeField, Range(0f, 1f)] private float _fillAlpha = 0.35f;

        private float _duration;
        private float _elapsed;

        /// <summary>Base colour.</summary>
        protected Color BaseColor => _color;
        /// <summary>0..1 progress of the windup.</summary>
        protected float Progress => _duration > 0f ? Mathf.Clamp01(_elapsed / _duration) : 1f;
        /// <summary>Pulsing outline alpha right now.</summary>
        protected float OutlineAlpha => Mathf.Lerp(_outlineAlphaMin, _outlineAlphaMax, 0.5f + 0.5f * Mathf.Sin(_elapsed * _pulseRate * Mathf.PI * 2f));
        /// <summary>Fill alpha (grows with progress).</summary>
        protected float FillAlpha => _fillAlpha * (0.4f + 0.6f * Progress);

        /// <inheritdoc/>
        public void OnTakenFromPool() => _elapsed = 0f;

        /// <summary>Start the countdown.</summary>
        protected void Begin(float seconds)
        {
            _duration = Mathf.Max(0.05f, seconds);
            _elapsed = 0f;
            Refresh();
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            Refresh();
            if (_elapsed >= _duration) PoolRegistry.Release(gameObject);
        }

        /// <summary>Redraw for the current progress/pulse.</summary>
        protected abstract void Refresh();
    }
}
