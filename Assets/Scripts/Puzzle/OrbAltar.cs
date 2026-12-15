using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace AncientDungeon.Puzzle
{
    /// <summary>Altar of the Great Gate hall: shows its orb once the player has collected it.</summary>
    public class OrbAltar : MonoBehaviour
    {
        public int color;
        public SpriteRenderer orb;
        public Light2D glow;

        void Start()
        {
            if (PuzzleGame.Instance) PuzzleGame.Instance.OrbsChanged += Refresh;
            Refresh();
        }

        void OnDestroy() { if (PuzzleGame.Instance) PuzzleGame.Instance.OrbsChanged -= Refresh; }

        void Refresh()
        {
            bool has = PuzzleGame.Instance && PuzzleGame.Instance.HasOrb(color);
            if (orb) orb.enabled = has;
            if (glow) glow.intensity = has ? 0.9f : 0.25f;
        }
    }
}
