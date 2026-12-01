using PrimeTween;
using UnityEngine;

namespace LastDescent.Boss
{
    /// <summary>Translucent bubble around the Guardian whose opacity follows the armor fraction; flickers when armor soaks a hit.</summary>
    public class ArmorShieldVisual : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer _bubble;
        [SerializeField] private Color _color = new(0.6f, 0.3f, 1f, 1f);
        [SerializeField, Range(0f, 1f)] private float _maxAlpha = 0.45f;
        [SerializeField, Min(0f)] private float _pulseScale = 0.06f;

        private float _fraction;

        private void OnEnable() => Set(_fraction);

        /// <summary>Show armor at <paramref name="fraction"/> (0 hides the bubble).</summary>
        public void Set(float fraction)
        {
            _fraction = Mathf.Clamp01(fraction);
            if (!_bubble) return;
            _bubble.enabled = _fraction > 0.001f;
            var c = _color; c.a = _maxAlpha * (0.25f + 0.75f * _fraction);
            _bubble.color = c;
        }

        /// <summary>Quick flash when armor absorbs damage.</summary>
        public void Hit()
        {
            if (!_bubble || !_bubble.enabled) return;
            var c = _color; c.a = _maxAlpha * (0.25f + 0.75f * _fraction);
            Tween.StopAll(_bubble);
            Tween.StopAll(_bubble.transform);
            _bubble.color = Color.white;
            Tween.Color(_bubble, c, 0.15f, Ease.OutQuad);
            var s = _bubble.transform.localScale;
            Tween.Scale(_bubble.transform, s * (1f + _pulseScale), s, 0.15f, Ease.OutQuad);
        }
    }
}
