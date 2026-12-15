using System;
using UnityEngine;

namespace AncientDungeon.Puzzle
{
    /// <summary>
    /// Floor lever. Toggle: flips each use. OneShot: pulled once (shortcut doors).
    /// Board: every pull is reported to a <see cref="BrazierBoard"/>.
    /// </summary>
    public class Lever : Interactable
    {
        public enum Mode { Toggle, OneShot, Board }

        public Mode mode = Mode.Toggle;
        public SpriteRenderer spriteRenderer;
        public Sprite offSprite, onSprite;
        public bool locked;

        public event Action<Lever> Pulled;

        public override bool CanInteract => !locked && !(mode == Mode.OneShot && IsActive);

        protected override void OnEnable() { base.OnEnable(); Changed += ShowState; }
        protected override void OnDisable() { base.OnDisable(); Changed -= ShowState; }

        public override void Interact()
        {
            SetActive(!IsActive);
            Pulled?.Invoke(this);
        }

        // the sprite follows the state, also when an online client gets it from the server
        void ShowState(PuzzleSignal _)
        {
            if (spriteRenderer) spriteRenderer.sprite = IsActive ? onSprite : offSprite;
        }
    }
}
