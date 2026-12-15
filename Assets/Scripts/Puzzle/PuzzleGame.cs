using System;
using UnityEngine;

namespace AncientDungeon.Puzzle
{
    /// <summary>
    /// Puzzle-map state: collected orbs, the interact prompt per player, messages (toast) and titles.
    /// Drawn by the game's pixel HUD (LastDescent.UI.MayaHud), like map 1's HUD.
    /// </summary>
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
                ? $"All {orbsRequired} orbs found! Go to the Great Gate of Kukulkan."
                : $"Orb found ({OrbCount}/{orbsRequired}).");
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

        /// <summary>Prompt shown for <paramref name="player"/> (e.g. "[E]  Pull lever"), or null.</summary>
        public string Prompt(int player) => player >= 0 && player < _prompts.Length ? _prompts[player] : null;
        /// <summary>The current message, or null when none is showing.</summary>
        public string CurrentToast => _toast != null && Time.time < _toastUntil ? _toast : null;
        /// <summary>The current title, or null when none is showing.</summary>
        public string CurrentTitle => _title != null && Time.time < _titleUntil ? _title : null;
        /// <summary>Title fade (1 = fully shown, fading out over its last half second).</summary>
        public float TitleAlpha => Mathf.Clamp01((_titleUntil - Time.time) / 0.5f);
    }
}
