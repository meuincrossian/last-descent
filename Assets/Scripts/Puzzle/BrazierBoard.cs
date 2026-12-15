using UnityEngine;

namespace AncientDungeon.Puzzle
{
    /// <summary>
    /// "Lights out" in reverse: lever i flips brazier i and its two neighbours. Solved when every brazier burns.
    /// </summary>
    public class BrazierBoard : PuzzleSignal
    {
        public Brazier[] braziers = new Brazier[0];
        public Lever[] levers = new Lever[0];

        void OnEnable() { foreach (var l in levers) if (l) l.Pulled += OnPulled; }
        void OnDisable() { foreach (var l in levers) if (l) l.Pulled -= OnPulled; }

        void OnPulled(Lever l)
        {
            if (IsActive) return;
            int i = System.Array.IndexOf(levers, l);
            for (int k = i - 1; k <= i + 1; k++)
                if (k >= 0 && k < braziers.Length && braziers[k]) braziers[k].SetLit(!braziers[k].lit);
            foreach (var b in braziers) if (b && !b.lit) return;
            foreach (var lv in levers) if (lv) lv.locked = true;
            SetActive(true);
        }
    }
}
