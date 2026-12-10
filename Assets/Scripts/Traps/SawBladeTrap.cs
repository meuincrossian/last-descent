using System.Collections.Generic;
using UnityEngine;

namespace AncientDungeon.Traps
{
    /// <summary>A spinning saw blade that runs back and forth along a floor rail, cutting whatever it passes.</summary>
    public class SawBladeTrap : TrapBase
    {
        public Transform blade;
        public SpriteRenderer bladeRenderer;
        public Sprite[] spinFrames;
        [Tooltip("Rail length in tiles; the trap's origin is the middle of the rail.")]
        public float railLength = 3f;
        public float speed = 2.4f;
        public float spinFps = 18f;
        public float radius = 0.42f;
        public float damage = 6f;
        public float hitCooldown = 0.35f;

        readonly List<Health> _hits = new();
        float _t;

        void Update()
        {
            float travel = Mathf.Max(0f, railLength - 1f);
            _t += Time.deltaTime * speed / Mathf.Max(0.01f, travel);
            // ease in/out at the rail ends
            float x = (Mathf.SmoothStep(0f, 1f, Mathf.PingPong(_t, 1f)) - 0.5f) * travel;
            blade.localPosition = new Vector3(x, blade.localPosition.y, 0f);
            if (spinFrames != null && spinFrames.Length > 0)
                bladeRenderer.sprite = spinFrames[Mathf.FloorToInt(Time.time * spinFps) % spinFrames.Length];

            // the blade stands upright with its pivot on the slot; hit around its visible upper half
            OverlapCircle(blade.position + Vector3.up * 0.15f, radius, _hits);
            foreach (var h in _hits) Hit(h, damage, hitCooldown);
        }
    }
}
