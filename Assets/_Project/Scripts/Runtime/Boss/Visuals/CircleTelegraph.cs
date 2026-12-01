using UnityEngine;

namespace LastDescent.Boss
{
    /// <summary>Circle AoE marker: a pulsing ring outline plus a disc that fills up until impact.
    /// Sprites are 2 units wide, so scale = radius.</summary>
    public class CircleTelegraph : Telegraph
    {
        [SerializeField] private SpriteRenderer _ring;
        [SerializeField] private SpriteRenderer _fill;

        /// <summary>Show at <paramref name="center"/> for <paramref name="seconds"/>.</summary>
        public void Play(Vector2 center, float radius, float seconds)
        {
            transform.position = center;
            if (_ring) _ring.transform.localScale = Vector3.one * radius;
            Begin(seconds);
        }

        /// <inheritdoc/>
        protected override void Refresh()
        {
            float radius = _ring ? _ring.transform.localScale.x : 1f;
            if (_ring) _ring.color = WithAlpha(BaseColor, OutlineAlpha);
            if (_fill)
            {
                _fill.transform.localScale = Vector3.one * (radius * Progress);
                _fill.color = WithAlpha(BaseColor, FillAlpha);
            }
        }

        private static Color WithAlpha(Color c, float a) { c.a = a; return c; }
    }
}
