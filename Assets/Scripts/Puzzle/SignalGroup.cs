using UnityEngine;

namespace AncientDungeon.Puzzle
{
    /// <summary>Active while every input is active (e.g. all three crate plates pressed at once).</summary>
    public class SignalGroup : PuzzleSignal
    {
        public PuzzleSignal[] inputs = new PuzzleSignal[0];
        [Tooltip("Once solved, stay solved even if an input lets go.")]
        public bool latch = true;
        public string solvedMessage;

        void OnEnable()
        {
            foreach (var i in inputs) if (i) i.Changed += OnInput;
            Evaluate();
        }

        void OnDisable()
        {
            foreach (var i in inputs) if (i) i.Changed -= OnInput;
        }

        void OnInput(PuzzleSignal _) => Evaluate();

        void Evaluate()
        {
            if (!PuzzleGame.IsAuthority || (latch && IsActive)) return;   // online client: the server decides
            bool all = inputs.Length > 0;
            foreach (var i in inputs) if (!i || !i.IsActive) { all = false; break; }
            bool was = IsActive;
            SetActive(all);
            if (all && !was && !string.IsNullOrEmpty(solvedMessage)) PuzzleGame.Toast(solvedMessage);
        }
    }
}
