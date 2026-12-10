using LastDescent.Core;
using PrimeTween;
using UnityEngine;

namespace LastDescent.Boss
{
    /// <summary>Expanding, fading ring (slam impact, roar, pylon break). Pooled; optional particle burst child.</summary>
    public class ShockwaveFx : MonoBehaviour, IPooled
    {
        [SerializeField] private SpriteRenderer _ring;
        [SerializeField] private ParticleSystem _particles;
        [SerializeField, Min(0.05f)] private float _duration = 0.5f;
        [SerializeField] private Color _color = new(0.75f, 0.35f, 1f, 0.9f);

        /// <inheritdoc/>
        public void OnTakenFromPool() { }

        /// <summary>Play at <paramref name="position"/> growing to <paramref name="radius"/>; <paramref name="tint"/> overrides the colour if alpha &gt; 0.</summary>
        public void Play(Vector2 position, float radius, Color tint = default)
        {
            transform.position = position;
            Tween.StopAll(this);
            var color = tint.a > 0f ? tint : _color;
            if (_ring)
            {
                Tween.StopAll(_ring.transform);
                Tween.StopAll(_ring);
                _ring.color = color;
                Tween.Scale(_ring.transform, Vector3.one * (radius * 0.2f), Vector3.one * radius, _duration, Ease.OutCubic);
                Tween.Alpha(_ring, color.a, 0f, _duration, Ease.InQuad);
            }
            if (_particles)
            {
                var shape = _particles.shape;
                shape.radius = Mathf.Max(0.1f, radius * 0.5f);
                var main = _particles.main;
                main.startColor = color;
                _particles.Clear(true);
                _particles.Play(true);
            }
            float life = _particles ? Mathf.Max(_duration, _particles.main.startLifetime.constantMax) : _duration;
            Tween.Delay(this, life + 0.05f, fx => PoolRegistry.Release(fx.gameObject), warnIfTargetDestroyed: false);
        }
    }
}
