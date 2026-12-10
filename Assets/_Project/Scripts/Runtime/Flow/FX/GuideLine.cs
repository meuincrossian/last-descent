using System.Collections.Generic;
using PrimeTween;
using UnityEngine;
using UnityEngine.AI;

namespace LastDescent.Flow
{
    /// <summary>
    /// Guide trail on the floor (GDD "Dấu Sáng Ấn Thạch") from the local player to the next objective;
    /// <see cref="GuideDirector"/> moves its start with the player every frame (<see cref="SetEnds"/>).
    /// A row of glowing dots that flows toward the objective along the navmesh path (around walls, not through
    /// them), with an arrow just ahead of the player. Dots taper in at both ends. Local visual only.
    /// The LineRenderer stays on the prefab only for its unlit material; it is not drawn.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public class GuideLine : MonoBehaviour
    {
        [SerializeField] private ParticleSystem _motes;
        [Tooltip("Dot diameter in world units.")]
        [SerializeField, Min(0.05f)] private float _width = 0.35f;
        [SerializeField] private Color _color = new(0.55f, 0.9f, 1f, 0.9f);
        [Tooltip("World units between dots.")]
        [SerializeField, Min(0.1f)] private float _tileLength = 0.7f;
        [Tooltip("How fast the dots flow toward the objective, in world units per second.")]
        [SerializeField] private float _scrollSpeed = 2.2f;
        [SerializeField, Min(0f)] private float _fadeSeconds = 0.6f;

        private const float StartGap = 0.9f;        // keep the player's feet clear
        private const float EndGap = 0.4f;
        private const float TaperLength = 1.5f;     // dots grow/fade over this distance at both ends
        private const float RepathSeconds = 0.25f;
        private const int MaxDots = 160;

        private static Sprite s_dot, s_arrow;

        private LineRenderer _line;
        private Material _material;
        private readonly List<SpriteRenderer> _dots = new();
        private SpriteRenderer _arrow;
        private readonly List<Vector3> _points = new();
        private readonly List<float> _cumulative = new();
        private NavMeshPath _path; // created in Awake: Unity forbids NavMeshPath in field initializers
        private Vector3 _pathGoal;
        private float _nextRepath;
        private float _alpha;
        private Tween _fade;

        /// <summary>True while shown (or fading in).</summary>
        public bool IsShown { get; private set; }

        private void Awake()
        {
            _path = new NavMeshPath();
            _line = GetComponent<LineRenderer>();
            _line.enabled = false;
            var shader = _line.sharedMaterial ? _line.sharedMaterial.shader : Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            _material = new Material(shader); // unlit: the trail must read in dark rooms
            if (_motes) _motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (!s_dot) s_dot = MakeDot();
            if (!s_arrow) s_arrow = MakeArrow();
            _arrow = NewRenderer("Arrow", s_arrow, 52);
            SetAlpha(0f);
        }

        private void Update()
        {
            if (_alpha <= 0f || _points.Count < 2) { HideAll(); return; }
            Layout();
        }

        /// <summary>Show the trail from <paramref name="from"/> to <paramref name="to"/> (fades in).</summary>
        public void Show(Vector3 from, Vector3 to)
        {
            bool wasShown = IsShown;
            _nextRepath = 0f;
            SetEnds(from, to);
            IsShown = true;
            if (!wasShown) FadeTo(1f, null);
        }

        /// <summary>Move both ends without restarting the fade (called every frame while following the player).</summary>
        public void SetEnds(Vector3 from, Vector3 to)
        {
            from.z = to.z = 0f;
            if (Time.time >= _nextRepath || (to - _pathGoal).sqrMagnitude > 0.01f)
            {
                _nextRepath = Time.time + RepathSeconds;
                _pathGoal = to;
                BuildPath(from, to);
            }
            if (_points.Count >= 2) _points[0] = from; // the trail always starts at the player's feet
            else { _points.Clear(); _points.Add(from); _points.Add(to); }
        }

        /// <summary>Fade out and hide.</summary>
        public void Hide()
        {
            if (!IsShown) return;
            IsShown = false;
            FadeTo(0f, null);
        }

        // Navmesh path (around walls) when there is a baked 2D navmesh, else a straight line.
        private void BuildPath(Vector3 from, Vector3 to)
        {
            _points.Clear();
            if (NavMesh.SamplePosition(from, out var a, 1.5f, NavMesh.AllAreas)
                && NavMesh.SamplePosition(to, out var b, 3f, NavMesh.AllAreas)
                && NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, _path)
                && _path.status != NavMeshPathStatus.PathInvalid && _path.corners.Length >= 2)
            {
                foreach (var c in _path.corners) _points.Add(new Vector3(c.x, c.y, 0f));
                _points[^1] = to;
            }
            else
            {
                _points.Add(from);
                _points.Add(to);
            }
        }

        private void Layout()
        {
            _cumulative.Clear();
            float total = 0f;
            _cumulative.Add(0f);
            for (int i = 1; i < _points.Count; i++)
            {
                total += Vector3.Distance(_points[i - 1], _points[i]);
                _cumulative.Add(total);
            }

            float spacing = _tileLength;
            float offset = Mathf.Repeat(Time.time * _scrollSpeed, spacing);
            int used = 0;
            for (float d = StartGap + offset; d < total - EndGap && used < MaxDots; d += spacing)
            {
                float taper = Mathf.Min(Mathf.Clamp01((d - StartGap) / TaperLength), Mathf.Clamp01((total - EndGap - d) / TaperLength));
                var dot = used < _dots.Count ? _dots[used] : AddDot();
                dot.transform.position = PointAt(d, out _);
                dot.transform.localScale = Vector3.one * (_width * Mathf.Lerp(0.45f, 1f, taper));
                dot.color = WithAlpha(taper);
                dot.enabled = true;
                used++;
            }
            for (int i = used; i < _dots.Count; i++) _dots[i].enabled = false;

            // Arrow just ahead of the player, pointing where to walk.
            bool arrow = total > StartGap + 0.3f;
            _arrow.enabled = arrow;
            if (!arrow) return;
            float ad = Mathf.Min(StartGap * 0.75f, total * 0.5f);
            _arrow.transform.position = PointAt(ad, out var dir);
            _arrow.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            _arrow.transform.localScale = Vector3.one * (_width * 1.8f * (1f + 0.08f * Mathf.Sin(Time.time * 6f)));
            _arrow.color = WithAlpha(1f);
        }

        private Vector3 PointAt(float distance, out Vector3 direction)
        {
            for (int i = 1; i < _points.Count; i++)
            {
                if (distance > _cumulative[i] && i < _points.Count - 1) continue;
                float segment = _cumulative[i] - _cumulative[i - 1];
                direction = segment > 0f ? (_points[i] - _points[i - 1]) / segment : Vector3.right;
                float t = segment > 0f ? Mathf.Clamp01((distance - _cumulative[i - 1]) / segment) : 0f;
                return Vector3.Lerp(_points[i - 1], _points[i], t);
            }
            direction = Vector3.right;
            return _points[0];
        }

        private Color WithAlpha(float k)
        {
            var c = _color;
            c.a *= _alpha * k;
            return c;
        }

        private SpriteRenderer AddDot()
        {
            var sr = NewRenderer("Dot", s_dot, 51);
            _dots.Add(sr);
            return sr;
        }

        private SpriteRenderer NewRenderer(string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sharedMaterial = _material;
            sr.sortingLayerID = _line.sortingLayerID;
            sr.sortingOrder = order;
            sr.enabled = false;
            return sr;
        }

        private void HideAll()
        {
            foreach (var d in _dots) d.enabled = false;
            if (_arrow) _arrow.enabled = false;
        }

        private void FadeTo(float target, System.Action done)
        {
            if (_fade.isAlive) _fade.Stop();
            _fade = Tween.Custom(_alpha, target, _fadeSeconds, SetAlpha, Ease.OutSine);
            if (done != null) _fade.OnComplete(done);
        }

        private void SetAlpha(float a) => _alpha = a;

        // Soft round glow: bright core, smooth falloff. 1 world unit across (scaled per dot).
        private static Sprite MakeDot()
        {
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            float r = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - r) * (x - r) + (y - r) * (y - r)) / r;
                float core = Mathf.Clamp01(1f - d / 0.45f);
                float glow = Mathf.Pow(Mathf.Clamp01(1f - d), 2f);
                float a = Mathf.Clamp01(core + glow * 0.6f);
                byte w = (byte)(255 * Mathf.Lerp(0.75f, 1f, core));
                px[y * size + x] = new Color32(w, w, w, (byte)(255 * a));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        // Chevron pointing +X with soft edges. 1 world unit across.
        private static Sprite MakeArrow()
        {
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size, v = (y + 0.5f) / size - 0.5f;
                // Distance to the two arms of a ">" from (0.2, ±0.4) to (0.8, 0).
                float d = Mathf.Min(SegmentDistance(u, v, 0.2f, 0.4f, 0.8f, 0f), SegmentDistance(u, v, 0.2f, -0.4f, 0.8f, 0f));
                float a = Mathf.Clamp01((0.12f - d) / 0.05f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(255 * a));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static float SegmentDistance(float px, float py, float ax, float ay, float bx, float by)
        {
            var p = new Vector2(px, py); var a = new Vector2(ax, ay); var b = new Vector2(bx, by);
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        private void OnDestroy()
        {
            if (_fade.isAlive) _fade.Stop();
            if (_material) Destroy(_material);
        }
    }
}
