using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace AncientDungeon.Puzzle
{
    /// <summary>Coloured floor rune of the memory puzzle: glows on demand and reports when the player steps on it.</summary>
    public class RuneTile : MonoBehaviour
    {
        public int color;
        public SpriteRenderer spriteRenderer;
        public Sprite offSprite, onSprite;
        public Light2D glowLight;
        [Tooltip("Off for wall display runes that only show the sequence.")]
        public bool steppable = true;

        public event Action<RuneTile> Stepped;
        /// <summary>True while the rune glows (online play mirrors it to the client).</summary>
        public bool IsLit { get; private set; }
        bool _on;

        void Start() => Glow(false);

        public void Glow(bool on)
        {
            IsLit = on;
            if (spriteRenderer) spriteRenderer.sprite = on ? onSprite : offSprite;
            if (glowLight) glowLight.enabled = on;
        }

        void Update()
        {
            if (!steppable) return;
            bool on = false;
            foreach (var p in TopDownPlayer.All)
            {
                Vector2 d = (Vector2)p.transform.position + new Vector2(0f, 0.2f) - ((Vector2)transform.position + new Vector2(0f, 0.5f));
                if (Mathf.Abs(d.x) < 0.45f && Mathf.Abs(d.y) < 0.45f) { on = true; break; }
            }
            if (on && !_on) Stepped?.Invoke(this);
            _on = on;
        }
    }
}
