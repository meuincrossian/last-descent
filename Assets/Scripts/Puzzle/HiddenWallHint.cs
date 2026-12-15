using UnityEngine;

namespace AncientDungeon.Puzzle
{
    /// <summary>
    /// Light sign of a hidden wall: jade light seeps through its crack when a player comes close.
    /// Gone once the wall has opened.
    /// </summary>
    public class HiddenWallHint : MonoBehaviour
    {
        public DoorController door;
        public SpriteRenderer glow;
        [Tooltip("The glow starts at this distance (tiles) and is full when next to the wall.")]
        public float radius = 4.5f;
        public float maxAlpha = 0.9f;

        void Update()
        {
            if (!glow) return;
            float target = 0f;
            if (!door || door.IsClosed)
            {
                float best = float.MaxValue;
                foreach (var p in TopDownPlayer.All)
                    if (p) best = Mathf.Min(best, Vector2.Distance(p.transform.position, transform.position));
                target = Mathf.Clamp01(1f - (best - 1.5f) / (radius - 1.5f));
                target *= 0.7f + 0.3f * Mathf.Sin(Time.time * 3f);      // slow pulse, like breathing
            }
            var c = glow.color;
            c.a = Mathf.MoveTowards(c.a, target * maxAlpha, Time.deltaTime * 2f);
            glow.color = c;
        }
    }
}
