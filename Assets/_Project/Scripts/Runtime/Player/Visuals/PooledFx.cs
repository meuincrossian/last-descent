using LastDescent.Core;
using PrimeTween;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>
    /// Short-lived cosmetic (slash arc, impact spark, explosion). Fades out with PrimeTween and
    /// returns itself to <see cref="PoolRegistry"/>.
    /// </summary>
    public class PooledFx : MonoBehaviour, IPooled
    {
        [SerializeField, Min(0.02f)] private float _lifetime = 0.2f;
        [Tooltip("Scale multiplier reached at the end of the lifetime.")]
        [SerializeField, Min(0f)] private float _endScale = 1.2f;
        [SerializeField] private SpriteRenderer _renderer;

        private Color _baseColor = Color.white;
        private Vector3 _baseScale = Vector3.one;
        private bool _captured;

        private void Awake()
        {
            if (!_renderer) _renderer = GetComponentInChildren<SpriteRenderer>();
            if (_renderer) _baseColor = _renderer.color;
            _baseScale = transform.localScale;
            _captured = true;
        }

        /// <inheritdoc/>
        public void OnTakenFromPool()
        {
            if (!_captured) Awake();
            transform.localScale = _baseScale;
            if (_renderer)
            {
                _renderer.color = _baseColor;
                Tween.Alpha(_renderer, 0f, _lifetime, Ease.InQuad);
            }
            // Scale relative to whatever the spawner set right after Get (one frame later).
            Tween.Delay(this, 0f, fx => Tween.Scale(fx.transform, fx.transform.localScale.x * fx._endScale, fx._lifetime * 0.9f, Ease.OutQuad), warnIfTargetDestroyed: false);
            Tween.Delay(this, _lifetime, fx => PoolRegistry.Release(fx.gameObject), warnIfTargetDestroyed: false);
        }

        private void OnDisable()
        {
            Tween.StopAll(this);
            Tween.StopAll(transform);
            if (_renderer) Tween.StopAll(_renderer);
        }
    }
}
