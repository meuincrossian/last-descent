using UnityEngine;

namespace AncientDungeon.Puzzle
{
    /// <summary>Opens a gate once every required signal is active at the same time.</summary>
    public class PuzzleDoor : MonoBehaviour
    {
        public DoorController door;
        public PuzzleSignal[] requires = new PuzzleSignal[0];
        [Tooltip("Off: any one required signal is enough (e.g. a hold plate OR a latch lever).")]
        public bool requireAll = true;
        [Tooltip("Stay open once opened.")]
        public bool latch = true;
        public string message;

        bool _open;

        void OnEnable()
        {
            foreach (var r in requires) if (r) r.Changed += OnSignal;
            Evaluate();
        }

        void OnDisable()
        {
            foreach (var r in requires) if (r) r.Changed -= OnSignal;
        }

        void OnSignal(PuzzleSignal _) => Evaluate();

        void Evaluate()
        {
            if (!PuzzleGame.IsAuthority || (_open && latch)) return;   // online client: doors come from the server
            bool all = requireAll && requires.Length > 0;
            foreach (var r in requires)
            {
                bool on = r && r.IsActive;
                if (requireAll && !on) { all = false; break; }
                if (!requireAll && on) { all = true; break; }
            }
            if (all == _open) return;
            _open = all;
            if (door) door.SetClosed(!all);
            if (all && !string.IsNullOrEmpty(message)) PuzzleGame.Toast(message);
        }
    }
}
