using System.Collections;
using UnityEngine;

namespace AncientDungeon.Puzzle
{
    /// <summary>
    /// Simon-style memory: the runes light up a sequence, the player walks over them in the same order.
    /// Each correct round adds one rune until the whole sequence is repeated.
    /// </summary>
    public class MemoryPuzzle : PuzzleSignal
    {
        public RuneTile[] tiles = new RuneTile[0];   // floor runes the player walks on, indexed by colour
        [Tooltip("Optional: runes in ANOTHER room that show the sequence instead of the floor (co-op).")]
        public RuneTile[] display = new RuneTile[0];
        public int[] sequence = new int[0];
        public int startLength = 3;
        public float showTime = 0.55f, gapTime = 0.25f;

        public bool Busy { get; private set; }
        bool _listening;
        int _length, _pos;

        void OnEnable() { foreach (var t in tiles) if (t) t.Stepped += OnStepped; }
        void OnDisable() { foreach (var t in tiles) if (t) t.Stepped -= OnStepped; }

        public void Begin()
        {
            if (IsActive || Busy || sequence.Length == 0) return;
            _length = Mathf.Min(startLength, sequence.Length);
            StartCoroutine(Play());
        }

        IEnumerator Play()
        {
            Busy = true; _listening = false;
            yield return new WaitForSeconds(0.5f);
            // a new round starts dark: no rune left lit from the steps of the last round
            foreach (var r in tiles) if (r) r.Glow(false);
            foreach (var r in display) if (r) r.Glow(false);
            for (int k = 0; k < _length; k++)
            {
                var t = Shown(sequence[k]);
                t.Glow(true);
                yield return new WaitForSeconds(showTime);
                t.Glow(false);
                yield return new WaitForSeconds(gapTime);
            }
            Busy = false; _listening = true; _pos = 0;
            PuzzleGame.Toast($"Bước lên {_length} ấn theo đúng thứ tự.", 2.5f);
        }

        RuneTile Shown(int color) => display.Length > color && display[color] ? display[color] : tiles[color];

        void OnStepped(RuneTile t)
        {
            if (!_listening) return;
            StartCoroutine(Blink(t));
            if (t.color != sequence[_pos])
            {
                _listening = false;
                StartCoroutine(Fail());
                return;
            }
            if (++_pos < _length) return;

            _listening = false;
            if (_length >= sequence.Length)
            {
                SetActive(true);
                foreach (var r in tiles) r.Glow(true);
                foreach (var r in display) if (r) r.Glow(true);
                PuzzleGame.Toast("Ký ức đã được đánh thức - một viên ngọc hiện ra!");
            }
            else
            {
                _length++;
                StartCoroutine(Play());
            }
        }

        IEnumerator Blink(RuneTile t)
        {
            t.Glow(true);
            yield return new WaitForSeconds(0.25f);
            // always switch the stepped rune off again (the next round may already be starting: it is Busy then)
            if (!IsActive) t.Glow(false);
        }

        IEnumerator Fail()
        {
            Busy = true;
            PuzzleGame.Toast("Sai thứ tự! Chạm vào tinh thể để thử lại.", 3f);
            for (int k = 0; k < 2; k++)
            {
                foreach (var r in tiles) r.Glow(true);
                foreach (var r in display) if (r) r.Glow(true);
                yield return new WaitForSeconds(0.15f);
                foreach (var r in tiles) r.Glow(false);
                foreach (var r in display) if (r) r.Glow(false);
                yield return new WaitForSeconds(0.15f);
            }
            Busy = false;
        }
    }
}
