using UnityEngine;

namespace AncientDungeon.Puzzle
{
    /// <summary>Floor plate: active while the player and/or a push block stands on it.</summary>
    public class PressurePlate : PuzzleSignal
    {
        public enum Accept { Both, Player, Blocks }

        public Accept accept = Accept.Both;
        public SpriteRenderer spriteRenderer;
        public Sprite upSprite, downSprite;
        public Vector2 size = new(0.6f, 0.6f);

        Vector2 Center => (Vector2)transform.position + new Vector2(0f, 0.5f);

        void OnEnable() => Changed += ShowState;
        void OnDisable() => Changed -= ShowState;

        void ShowState(PuzzleSignal _)
        {
            if (spriteRenderer) spriteRenderer.sprite = IsActive ? downSprite : upSprite;
        }

        void FixedUpdate()
        {
            if (!PuzzleGame.IsAuthority) return;   // online client: the server says who stands on it
            bool pressed = false;
            foreach (var c in Physics2D.OverlapBoxAll(Center, size, 0f))
            {
                if (c.isTrigger) continue;
                if (accept != Accept.Blocks && c.CompareTag("Player")) { pressed = true; break; }
                if (accept != Accept.Player && c.GetComponentInParent<PushBlock>()) { pressed = true; break; }
            }
            SetActive(pressed);
        }

        void OnDrawGizmos()
        {
            Gizmos.color = IsActive ? Color.green : Color.yellow;
            Gizmos.DrawWireCube(Center, size);
        }
    }
}
