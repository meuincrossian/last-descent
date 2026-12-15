using UnityEngine;

namespace AncientDungeon.Puzzle
{
    /// <summary>
    /// Solved when every dial shows the glyph of the code (the code is carved in other rooms).
    /// Dials come in pairs (0-1, 2-3) and so do the sun lamps: lamps 2k, 2k+1 show HOW MANY dials of pair k
    /// are right, not which. Each lamp pair sits on a layer only the OTHER player's camera renders, so the
    /// player turning a dial must be told by their partner, and the gate can still be solved by trial.
    /// </summary>
    public class GlyphLock : PuzzleSignal
    {
        public GlyphDial[] dials = new GlyphDial[0];
        public int[] code = new int[0];
        public Color solvedTint = new(1f, 0.85f, 0.55f);

        [Header("Feedback lamps (optional, two per dial pair)")]
        public SpriteRenderer[] lamps = new SpriteRenderer[0];
        public Sprite lampOff, lampOn;

        void OnEnable() { foreach (var d in dials) if (d) d.Rotated += OnRotated; Changed += OnSolved; }
        void OnDisable() { foreach (var d in dials) if (d) d.Rotated -= OnRotated; Changed -= OnSolved; }

        void Start() => ShowLamps();

        bool Right(int i) => i < dials.Length && i < code.Length && dials[i] && dials[i].index == code[i];

        void ShowLamps()
        {
            for (int i = 0; i < lamps.Length; i++)
            {
                int pair = i / 2;
                int n = (Right(pair * 2) ? 1 : 0) + (Right(pair * 2 + 1) ? 1 : 0);
                if (lamps[i]) lamps[i].sprite = i % 2 < n ? lampOn : lampOff;
            }
        }

        void OnRotated(GlyphDial _)
        {
            if (IsActive || dials.Length != code.Length) return;
            ShowLamps();
            if (!PuzzleGame.IsAuthority) return;   // online client: the server says when it is solved
            for (int i = 0; i < dials.Length; i++) if (!Right(i)) return;
            SetActive(true);
        }

        // solved look, also when an online client gets the state from the server
        void OnSolved(PuzzleSignal _)
        {
            if (!IsActive) return;
            foreach (var d in dials)
            {
                d.locked = true;
                if (d.spriteRenderer) d.spriteRenderer.color = solvedTint;
            }
        }
    }
}
