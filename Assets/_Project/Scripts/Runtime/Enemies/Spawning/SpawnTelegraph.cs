using LastDescent.Core;
using PrimeTween;
using UnityEngine;

namespace LastDescent.Enemies
{
    /// <summary>
    /// Glowing circle on the floor where an enemy is about to appear. Local-only visual, pooled
    /// through <see cref="PoolRegistry"/>; every machine plays it from the pillar's RPC.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class SpawnTelegraph : MonoBehaviour, IPooled
    {
        [SerializeField] private Color _color = new(0.75f, 0.3f, 1f, 0.85f);
        [SerializeField, Min(0.1f)] private float _size = 1.2f;

        private SpriteRenderer _renderer;

        private void Awake() => _renderer = GetComponent<SpriteRenderer>();

        /// <inheritdoc/>
        public void OnTakenFromPool()
        {
            if (!_renderer) _renderer = GetComponent<SpriteRenderer>();
            Tween.StopAll(transform);
            Tween.StopAll(_renderer);
        }

        /// <summary>Grow and pulse for <paramref name="duration"/> seconds, then flash out and return to the pool.</summary>
        public void Play(float duration)
        {
            var faded = _color; faded.a = 0f;
            _renderer.color = faded;
            Tween.Scale(transform, _size * 0.2f, _size, duration, Ease.OutBack);
            Tween.Color(_renderer, faded, _color, duration * 0.5f, Ease.OutQuad, cycles: 2, cycleMode: CycleMode.Yoyo);
            Tween.Delay(duration, ReturnToPool);
        }

        private void ReturnToPool()
        {
            if (this && gameObject.activeSelf) PoolRegistry.Release(gameObject);
        }
    }
}
