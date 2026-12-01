using UnityEngine;

namespace LastDescent.Boss
{
    /// <summary>Dash lane marker: a pulsing outline lane and an inner bar that grows to full width before the dash.</summary>
    public class LineTelegraph : Telegraph
    {
        [SerializeField] private LineRenderer _outline;
        [SerializeField] private LineRenderer _fill;

        private float _width;

        /// <summary>Show the lane from <paramref name="from"/> to <paramref name="to"/>.</summary>
        public void Play(Vector2 from, Vector2 to, float width, float seconds)
        {
            transform.position = from;
            _width = width;
            SetPoints(_outline, from, to);
            SetPoints(_fill, from, to);
            Begin(seconds);
        }

        /// <inheritdoc/>
        protected override void Refresh()
        {
            if (_outline)
            {
                _outline.widthMultiplier = _width;
                var c = BaseColor; c.a = OutlineAlpha * 0.6f;
                _outline.startColor = _outline.endColor = c;
            }
            if (_fill)
            {
                _fill.widthMultiplier = _width * Progress;
                var c = BaseColor; c.a = FillAlpha + 0.2f;
                _fill.startColor = _fill.endColor = c;
            }
        }

        private static void SetPoints(LineRenderer line, Vector2 a, Vector2 b)
        {
            if (!line) return;
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.SetPosition(0, a);
            line.SetPosition(1, b);
        }
    }
}
