using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace AncientDungeon.Puzzle
{
    /// <summary>Floating orb on a pedestal: appears when its puzzle is solved, collected by walking up to it.</summary>
    public class OrbPickup : MonoBehaviour
    {
        public int color;
        public PuzzleSignal source;
        public SpriteRenderer orb;
        public Light2D glow;
        public float pickupDistance = 1.1f;

        bool _visible, _collected;
        Vector3 _base;

        /// <summary>0 = hidden, 1 = shown on its pedestal, 2 = collected.</summary>
        public int State => _collected ? 2 : _visible ? 1 : 0;

        /// <summary>Online client: show the state the server decided (see <see cref="State"/>).</summary>
        public void ApplyServerState(int state)
        {
            _collected = state == 2;
            Show(state == 1, false);
        }

        void Start()
        {
            if (orb) _base = orb.transform.localPosition;
            if (source) source.Changed += OnSource;
            Show(!source || source.IsActive, false);
        }

        void OnDestroy() { if (source) source.Changed -= OnSource; }

        void OnSource(PuzzleSignal s) { if (s.IsActive && !_collected && !_visible) Show(true, true); }

        void Show(bool v, bool announce)
        {
            _visible = v;
            if (orb) orb.enabled = v;
            if (glow) glow.enabled = v;
            if (v && announce) PuzzleGame.Toast("Một viên ngọc vừa xuất hiện trên bệ đá!");
        }

        void Update()
        {
            if (!_visible || _collected) return;
            if (orb) orb.transform.localPosition = _base + new Vector3(0, Mathf.Sin(Time.time * 2.4f) * 0.06f, 0);
            if (!PuzzleGame.IsAuthority) return;   // online client: the server says who picked it up
            bool near = false;
            foreach (var p in TopDownPlayer.All)
                if (Vector2.Distance(p.transform.position, transform.position) <= pickupDistance) { near = true; break; }
            if (!near) return;
            _collected = true;
            Show(false, false);
            if (PuzzleGame.Instance) PuzzleGame.Instance.CollectOrb(color);
        }
    }
}
