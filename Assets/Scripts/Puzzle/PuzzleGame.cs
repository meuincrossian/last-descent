using System;
using UnityEngine;

namespace AncientDungeon.Puzzle
{
    /// <summary>Puzzle-map state (collected orbs) and a small on-screen HUD: orbs, interact prompt, messages.</summary>
    public class PuzzleGame : MonoBehaviour
    {
        public static PuzzleGame Instance { get; private set; }

        /// <summary>
        /// Online play: the player this machine controls (0 = P1, 1 = P2). Only that player's prompt is drawn and Esc is
        /// left to the game's pause menu. -1 (default): both players share this machine (two prompts, Esc quits).
        /// </summary>
        public static int LocalPlayer { get; set; } = -1;
        /// <summary>False on an online client: puzzle pieces show the server's decisions instead of making their own.</summary>
        public static bool IsAuthority { get; set; } = true;
        /// <summary>Raised by every <see cref="Toast"/> (online play forwards the server's messages to the client).</summary>
        public static event Action<string, float> Toasted;

        public int orbsRequired = 4;
        [Tooltip("Orb colours that exist in this map (HUD slots). Empty = all.")]
        public int[] mapOrbs = new int[0];
        public Color[] orbColors =
        {
            new(0.25f, 0.78f, 0.75f), new(0.34f, 0.80f, 0.93f), new(0.44f, 0.88f, 0.49f), new(0.98f, 0.67f, 0.28f),
        };

        public bool[] Orbs { get; private set; }
        public int OrbCount { get { int n = 0; foreach (var o in Orbs) if (o) n++; return n; } }
        public event Action OrbsChanged;

        readonly string[] _prompts = new string[2];
        string _toast, _title;
        float _toastUntil, _titleUntil;
        GUIStyle _style, _titleStyle;

        void Awake()
        {
            Instance = this;
            Orbs = new bool[orbColors.Length];
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Update()
        {
            if (LocalPlayer < 0 && UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true) Application.Quit();   // standalone builds: Esc quits
        }

        public bool HasOrb(int i) => Orbs != null && i >= 0 && i < Orbs.Length && Orbs[i];

        public void CollectOrb(int i)
        {
            if (Orbs == null || i < 0 || i >= Orbs.Length || Orbs[i]) return;
            Orbs[i] = true;
            OrbsChanged?.Invoke();
            Toast(OrbCount >= orbsRequired
                ? $"Đã đủ {orbsRequired} viên ngọc! Hãy đến Đại Môn Kukulkan."
                : $"Nhặt được ngọc ({OrbCount}/{orbsRequired}).");
        }

        public static void Toast(string text, float seconds = 4f)
        {
            Toasted?.Invoke(text, seconds);
            if (!Instance) { Debug.Log(text); return; }
            Instance._toast = text;
            Instance._toastUntil = Time.time + seconds;
        }

        public static void Title(string text, float seconds = 2.2f)
        {
            if (!Instance) return;
            Instance._title = text;
            Instance._titleUntil = Time.time + seconds;
        }

        public static void SetPrompt(int player, string text)
        {
            if (Instance && player >= 0 && player < Instance._prompts.Length) Instance._prompts[player] = text;
        }

        void OnGUI()
        {
            float s = Screen.height / 360f;
            _style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _titleStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            _style.fontSize = Mathf.RoundToInt(9 * s);
            _titleStyle.fontSize = Mathf.RoundToInt(16 * s);

            // collected orbs, top-left
            float d = 10 * s, pad = 6 * s;
            int shown = mapOrbs.Length > 0 ? mapOrbs.Length : Orbs.Length;
            Box(new Rect(pad, pad, shown * (d + 4 * s) + 6 * s, d + 6 * s), 0.45f);
            for (int j = 0; j < shown; j++)
            {
                int i = mapOrbs.Length > 0 ? mapOrbs[j] : j;
                if (i < 0 || i >= Orbs.Length) continue;
                var c = orbColors[i];
                GUI.color = Orbs[i] ? c : new Color(c.r * 0.3f, c.g * 0.3f, c.b * 0.3f, 0.9f);
                GUI.DrawTexture(new Rect(pad + 3 * s + j * (d + 4 * s), pad + 3 * s, d, d), Texture2D.whiteTexture);
            }
            GUI.color = Color.white;

            if (_title != null && Time.time < _titleUntil)
            {
                float a = Mathf.Clamp01((_titleUntil - Time.time) / 0.5f);
                Label(new Rect(0, Screen.height * 0.12f, Screen.width, 30 * s), _title, _titleStyle, a);
            }

            if (_toast != null && Time.time < _toastUntil)
            {
                float w = Mathf.Min(Screen.width * 0.8f, 420 * s), h = 44 * s;
                var r = new Rect((Screen.width - w) / 2, Screen.height - h - 34 * s, w, h);
                Box(r, 0.6f);
                Label(new Rect(r.x + 8 * s, r.y, r.width - 16 * s, r.height), _toast, _style, 1f);
            }

            // one prompt per player: P1 on the left half, P2 on the right half
            // (online: only this machine's player, centred)
            bool two = LocalPlayer < 0 && TopDownPlayer.All.Count > 1;
            for (int i = 0; i < _prompts.Length; i++)
            {
                if (string.IsNullOrEmpty(_prompts[i]) || (LocalPlayer >= 0 && i != LocalPlayer)) continue;
                float w = 150 * s, h = 16 * s;
                float cx = two ? Screen.width * (i == 0 ? 0.25f : 0.75f) : Screen.width * 0.5f;
                var r = new Rect(cx - w / 2, Screen.height * 0.62f, w, h);
                Box(r, 0.5f);
                Label(r, (two ? $"P{i + 1}  " : "") + _prompts[i], _style, 1f);
            }
        }

        static void Box(Rect r, float alpha)
        {
            GUI.color = new Color(0.07f, 0.045f, 0.02f, alpha);   // warm dark, like the temple
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        static void Label(Rect r, string text, GUIStyle st, float alpha)
        {
            GUI.color = new Color(0, 0, 0, 0.8f * alpha);
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), text, st);
            GUI.color = new Color(1f, 0.94f, 0.82f, alpha);
            GUI.Label(r, text, st);
            GUI.color = Color.white;
        }
    }
}
