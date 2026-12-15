using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace AncientDungeon.Puzzle
{
    /// <summary>Brazier that can be lit or put out (fire animation and light follow the state).</summary>
    public class Brazier : MonoBehaviour
    {
        public bool lit;
        public SpriteRenderer spriteRenderer;
        public Sprite litSprite, offSprite;
        public Light2D fireLight;
        public Animator fireAnimator;

        void Start() => SetLit(lit);

        public void SetLit(bool value)
        {
            lit = value;
            if (fireAnimator) fireAnimator.enabled = value;
            if (spriteRenderer) spriteRenderer.sprite = value ? litSprite : offSprite;
            if (fireLight) fireLight.enabled = value;
        }
    }
}
