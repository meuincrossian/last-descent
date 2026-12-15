using System.Collections;
using UnityEngine;

namespace AncientDungeon.Puzzle
{
    /// <summary>Red lever: sends every push block of a group back to where it started.</summary>
    public class ResetLever : Interactable
    {
        public string group;
        public SpriteRenderer spriteRenderer;
        public Sprite offSprite, onSprite;

        public override void Interact()
        {
            PushBlock.ResetGroup(group);
            PuzzleGame.Toast("The blocks are back in place.", 2.5f);
            StopAllCoroutines();
            StartCoroutine(Flick());
        }

        IEnumerator Flick()
        {
            if (!spriteRenderer) yield break;
            spriteRenderer.sprite = onSprite;
            yield return new WaitForSeconds(0.6f);
            spriteRenderer.sprite = offSprite;
        }
    }
}
