using UnityEngine;

namespace AncientDungeon.Puzzle
{
    /// <summary>
    /// Shared camera for two players: one full-screen view while both fit on screen,
    /// vertical split screen (P1 left, P2 right) as soon as they drift apart.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CoopCamera : MonoBehaviour
    {
        public Transform player1, player2;
        public Camera secondCamera;
        public Vector2 offset = new(0f, 0.5f);
        public float smoothTime = 0.12f;
        [Tooltip("Margin (world units) kept between a player and the screen edge before splitting.")]
        public Vector2 margin = new(3f, 2.5f);
        [Tooltip("World rects where the screen always stays split (private views, e.g. the Great Gate).")]
        public Rect[] splitZones = new Rect[0];

        Camera _cam;
        Vector3 _vel1, _vel2;
        bool _split;

        void Awake() => _cam = GetComponent<Camera>();

        void Start() => Apply(true);

        void LateUpdate() => Apply(false);

        void Apply(bool snap)
        {
            if (!player1) return;
            Vector2 a = (Vector2)player1.position + offset;
            if (!player2 || !secondCamera)
            {
                Follow(transform, a, ref _vel1, snap);
                return;
            }
            Vector2 b = (Vector2)player2.position + offset;

            float halfH = _cam.orthographicSize;
            float fullAspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            float halfW = halfH * fullAspect;
            Vector2 d = b - a;
            bool together = Mathf.Abs(d.x) < 2 * (halfW - margin.x) && Mathf.Abs(d.y) < 2 * (halfH - margin.y)
                            && !InZone(player1.position) && !InZone(player2.position);

            if (together != !_split || snap)
            {
                _split = !together;
                _cam.rect = _split ? new Rect(0, 0, 0.5f, 1) : new Rect(0, 0, 1, 1);
                secondCamera.rect = new Rect(0.5f, 0, 0.5f, 1);
                secondCamera.enabled = _split;
                secondCamera.orthographicSize = _cam.orthographicSize;
                if (_split) secondCamera.transform.position = new Vector3(b.x, b.y, secondCamera.transform.position.z);
            }

            if (_split)
            {
                Follow(transform, a, ref _vel1, snap);
                Follow(secondCamera.transform, b, ref _vel2, snap);
            }
            else Follow(transform, (a + b) / 2f, ref _vel1, snap);
        }

        bool InZone(Vector2 p)
        {
            foreach (var z in splitZones) if (z.Contains(p)) return true;
            return false;
        }

        void Follow(Transform t, Vector2 goal, ref Vector3 vel, bool snap)
        {
            var g = new Vector3(goal.x, goal.y, t.position.z);
            t.position = snap ? g : Vector3.SmoothDamp(t.position, g, ref vel, smoothTime);
        }
    }
}
