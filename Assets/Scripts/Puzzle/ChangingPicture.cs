using UnityEngine;

namespace AncientDungeon.Puzzle
{
    /// <summary>
    /// A stone picture that shows a random pattern for <see cref="period"/> seconds (a bar under it runs down).
    /// Players must copy the pattern with the inputs before time runs out; then the picture changes to a new
    /// pattern and the answer changes with it. Three kinds of input:
    /// Runes  - step on coloured floor runes in the order shown (wrong step restarts the order);
    /// Dials  - turn glyph dials to the glyphs shown;
    /// Levers - set levers up/down as shown.
    /// </summary>
    public class ChangingPicture : PuzzleSignal
    {
        public enum Kind { Runes, Dials, Levers }

        public Kind kind;
        public float period = 20f;
        public string solvedMessage;

        [Header("Picture")]
        public SpriteRenderer[] slots = new SpriteRenderer[0];
        public Transform timerBar;
        public Sprite[] symbols = new Sprite[0];       // runes: lit rune per colour; dials: glyphs; levers: [down, up]

        [Header("Inputs (one kind is used)")]
        public RuneTile[] runes = new RuneTile[0];     // by colour
        public GlyphDial[] dials = new GlyphDial[0];
        public Lever[] levers = new Lever[0];

        /// <summary>The answer the picture shows right now.</summary>
        public int[] Answer => _answer;
        /// <summary>Seconds until the picture changes (an online client sets it from the server).</summary>
        public float TimeLeft { get => _left; set => _left = value; }

        int[] _answer = new int[0];
        int _progress;
        float _left;
        Vector3 _barScale = Vector3.one;

        void Awake() => Changed += OnSolved;

        void Start()
        {
            if (timerBar) _barScale = timerBar.localScale;
            foreach (var r in runes) if (r) r.Stepped += OnStep;
            foreach (var d in dials) if (d) d.Rotated += _ => Check();
            foreach (var l in levers) if (l) l.Pulled += _ => Check();
            NewPicture();
        }

        void Update()
        {
            if (IsActive) return;
            if (PuzzleGame.IsAuthority) _left -= Time.deltaTime;   // online client: the time comes from the server
            if (timerBar) timerBar.localScale = new Vector3(_barScale.x * Mathf.Clamp01(_left / period), _barScale.y, 1f);
            // last 3 seconds: the picture flickers as a warning
            float a = _left < 3f ? (Mathf.Repeat(_left * 4f, 1f) < 0.5f ? 0.35f : 1f) : 1f;
            for (int i = 0; i < slots.Length; i++)
                if (slots[i]) slots[i].color = new Color(1f, 1f, 1f, kind == Kind.Runes && i < _progress ? 1f : a);
            if (_left <= 0f && PuzzleGame.IsAuthority) NewPicture();
        }

        /// <summary>Changes the picture now, as if time ran out.</summary>
        public void NewPicture()
        {
            int n = slots.Length;
            var old = _answer;
            for (int tries = 0; tries < 50; tries++)
            {
                _answer = new int[n];
                for (int i = 0; i < n; i++)
                {
                    int range = kind == Kind.Levers ? 2 : symbols.Length;
                    _answer[i] = Random.Range(0, range);
                    if (kind == Kind.Runes && i > 0) while (_answer[i] == _answer[i - 1]) _answer[i] = Random.Range(0, range);
                }
                if (!Same(old, _answer) && !Matches()) break;   // a new answer that is not already solved by the inputs
            }
            ShowAnswer(_answer);
        }

        /// <summary>Shows <paramref name="answer"/> as the new picture and restarts its time (online clients: the server's answer).</summary>
        public void ShowAnswer(int[] answer)
        {
            _answer = answer;
            int n = Mathf.Min(slots.Length, answer.Length);
            _progress = 0;
            foreach (var r in runes) if (r) r.Glow(false);
            for (int i = 0; i < n; i++)
                if (slots[i]) { slots[i].sprite = symbols[kind == Kind.Levers ? _answer[i] : _answer[i]]; slots[i].color = Color.white; }
            _left = period;
        }

        static bool Same(int[] a, int[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        bool Matches()
        {
            switch (kind)
            {
                case Kind.Dials:
                    for (int i = 0; i < _answer.Length; i++) if (i >= dials.Length || dials[i].index != _answer[i]) return false;
                    return true;
                case Kind.Levers:
                    for (int i = 0; i < _answer.Length; i++) if (i >= levers.Length || (levers[i].IsActive ? 1 : 0) != _answer[i]) return false;
                    return true;
                default:
                    return false;
            }
        }

        public void OnStep(RuneTile r)
        {
            if (IsActive || !PuzzleGame.IsAuthority) return;
            if (r.color == _answer[_progress])
            {
                r.Glow(true);
                _progress++;
                if (_progress >= _answer.Length) Solve();
                return;
            }
            // wrong rune: the order starts over (this step may be the first of a new try)
            _progress = 0;
            foreach (var t in runes) if (t) t.Glow(false);
            if (r.color == _answer[0]) { r.Glow(true); _progress = 1; }
        }

        void Check()
        {
            if (PuzzleGame.IsAuthority && !IsActive && Matches()) Solve();
        }

        void Solve()
        {
            SetActive(true);
            if (!string.IsNullOrEmpty(solvedMessage)) PuzzleGame.Toast(solvedMessage);
        }

        // solved look, also when an online client gets the state from the server
        void OnSolved(PuzzleSignal _)
        {
            if (!IsActive) return;
            foreach (var d in dials) if (d) d.locked = true;
            foreach (var l in levers) if (l) l.locked = true;
            foreach (var s in slots) if (s) s.color = new Color(1f, 0.85f, 0.45f);
            if (timerBar) timerBar.gameObject.SetActive(false);
        }
    }
}
