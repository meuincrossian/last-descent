using System;
using UnityEngine;

namespace AncientDungeon.Puzzle
{
    /// <summary>Stone dial showing one of six glyphs; each use turns it to the next one.</summary>
    public class GlyphDial : Interactable
    {
        public int index;
        public Sprite[] glyphs = new Sprite[0];
        public SpriteRenderer spriteRenderer;
        public bool locked;

        public event Action<GlyphDial> Rotated;

        public override bool CanInteract => !locked;

        void Start() => Refresh();

        public override void Interact()
        {
            if (glyphs.Length == 0) return;
            index = (index + 1) % glyphs.Length;
            Refresh();
            Rotated?.Invoke(this);
        }

        /// <summary>Online client: show the glyph the server's dial shows (raises <see cref="Rotated"/> so lamps follow).</summary>
        public void ApplyServerIndex(int value)
        {
            if (value == index) return;
            index = value;
            Refresh();
            Rotated?.Invoke(this);
        }

        void Refresh()
        {
            if (spriteRenderer && glyphs.Length > 0) spriteRenderer.sprite = glyphs[Mathf.Clamp(index, 0, glyphs.Length - 1)];
        }
    }
}
