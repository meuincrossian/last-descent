using LastDescent.Core;
using PrimeTween;
using UnityEngine;

namespace LastDescent.FX
{
    /// <summary>One pooled world-space number (legacy <see cref="TextMesh"/>): pops, rises, fades, returns to the pool.</summary>
    [RequireComponent(typeof(TextMesh))]
    public class DamageNumber : MonoBehaviour, IPooled
    {
        private TextMesh _text;
        private Vector3 _baseScale = Vector3.one;
        private Sequence _sequence;

        private void Awake()
        {
            _text = GetComponent<TextMesh>();
            _baseScale = transform.localScale;
        }

        /// <inheritdoc/>
        public void OnTakenFromPool() => _sequence.Stop();

        /// <summary>Show <paramref name="text"/> and animate it.</summary>
        public void Show(string text, Color color, float scale, float rise, float lifetime)
        {
            if (!_text) Awake();
            _text.text = text;
            _text.color = color;
            Vector3 size = _baseScale * scale;
            transform.localScale = size * 0.4f;
            Vector3 start = transform.position;

            _sequence = Sequence.Create()
                .Group(Tween.Scale(transform, size * 0.4f, size * 1.15f, lifetime * 0.2f, Ease.OutBack))
                .Chain(Tween.Scale(transform, size, lifetime * 0.15f))
                .Insert(0f, Tween.Position(transform, start, start + Vector3.up * rise, lifetime, Ease.OutCubic))
                .Insert(lifetime * 0.55f, Tween.Custom(color.a, 0f, lifetime * 0.45f, a =>
                {
                    var c = _text.color; c.a = a; _text.color = c;
                }))
                .ChainCallback(this, n => PoolRegistry.Release(n.gameObject));
        }
    }
}
