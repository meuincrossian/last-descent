using PrimeTween;
using UnityEngine;

namespace LastDescent.Flow
{
    /// <summary>
    /// Glowing rune line on the floor (GDD "Dấu Sáng Ấn Thạch") from the local player to the next objective;
    /// <see cref="GuideDirector"/> moves its start with the player every frame (<see cref="SetEnds"/>).
    /// LineRenderer with a tiled rune texture that slowly shimmers, plus small particles along it. Local visual only.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public class GuideLine : MonoBehaviour
    {
        [SerializeField] private ParticleSystem _motes;
        [SerializeField, Min(0.05f)] private float _width = 0.35f;
        [SerializeField] private Color _color = new(0.55f, 0.9f, 1f, 0.9f);
        [Tooltip("World units per rune tile.")]
        [SerializeField, Min(0.1f)] private float _tileLength = 1f;
        [SerializeField] private float _scrollSpeed = 0.35f;
        [SerializeField, Min(0f)] private float _fadeSeconds = 0.6f;

        private LineRenderer _line;
        private Material _material;
        private float _alpha;
        private Tween _fade;

        /// <summary>True while shown (or fading in).</summary>
        public bool IsShown { get; private set; }

        private void Awake()
        {
            _line = GetComponent<LineRenderer>();
            _line.useWorldSpace = true;
            _line.positionCount = 2;
            _line.textureMode = LineTextureMode.Tile;
            _line.widthMultiplier = _width;
            _material = _line.material; // per-instance copy so offsets don't leak
            SetAlpha(0f);
            _line.enabled = false;
        }

        private void Update()
        {
            if (IsShown && _material) _material.mainTextureOffset = new Vector2(-Time.time * _scrollSpeed, 0f);
        }

        /// <summary>Show the line from <paramref name="from"/> to <paramref name="to"/> (fades in).</summary>
        public void Show(Vector3 from, Vector3 to)
        {
            bool wasShown = IsShown;
            SetEnds(from, to);
            _line.enabled = true;
            IsShown = true;
            if (_motes) _motes.Play();
            if (!wasShown) FadeTo(1f, null);
        }

        /// <summary>Move both ends without restarting the fade (called every frame while following the player).</summary>
        public void SetEnds(Vector3 from, Vector3 to)
        {
            from.z = to.z = 0f;
            _line.SetPosition(0, from);
            _line.SetPosition(1, to);
            float length = Vector3.Distance(from, to);
            _line.textureScale = new Vector2(1f / _tileLength, 1f);

            if (_motes)
            {
                var t = _motes.transform;
                t.position = (from + to) * 0.5f;
                t.right = (to - from).sqrMagnitude > 0f ? (to - from).normalized : Vector3.right;
                var shape = _motes.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(length, _width, 0.1f);
                var emission = _motes.emission;
                emission.rateOverTime = Mathf.Clamp(length * 2f, 4f, 60f);
            }
        }

        /// <summary>Fade out and hide.</summary>
        public void Hide()
        {
            if (!IsShown) return;
            IsShown = false;
            if (_motes) _motes.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            FadeTo(0f, () => { if (_line) _line.enabled = false; });
        }

        private void FadeTo(float target, System.Action done)
        {
            if (_fade.isAlive) _fade.Stop();
            _fade = Tween.Custom(_alpha, target, _fadeSeconds, SetAlpha, Ease.OutSine);
            if (done != null) _fade.OnComplete(done);
        }

        private void SetAlpha(float a)
        {
            _alpha = a;
            if (!_line) return;
            var c = _color; c.a *= a;
            _line.startColor = c;
            _line.endColor = c;
        }

        private void OnDestroy()
        {
            if (_fade.isAlive) _fade.Stop();
            if (_material) Destroy(_material);
        }
    }
}
