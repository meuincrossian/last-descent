using System.Collections.Generic;
using LastDescent.Core;
using UnityEngine;

namespace LastDescent.UI
{
    /// <summary>
    /// Player options shown on the Settings screen (kit Phase 06 "Screen / setting_*"), stored in PlayerPrefs.
    /// <see cref="Apply"/> pushes the ones the engine can take directly: master volume (AudioListener), mute when
    /// unfocused, display mode, resolution, vertical sync and the framerate limit; it also copies the comfort, text,
    /// HUD and audio options into <see cref="PlayerOptions"/> (read by the runtime/HUD assemblies) and raises
    /// <see cref="PlayerOptions.Changed"/>. The other values are stored so gameplay/HUD code can read <see cref="Current"/>
    /// when it supports them.
    /// </summary>
    public sealed class GameSettings
    {
        private const string Prefix = "ld.settings.";

        /// <summary>Display mode choices (index into this list).</summary>
        public static readonly string[] DisplayModes = { "Fullscreen", "Windowed" };
        /// <summary>Framerate limit choices; 0 = unlimited.</summary>
        public static readonly int[] FrameLimits = { 30, 60, 120, 144, 0 };
        /// <summary>Text size choices (font size multipliers).</summary>
        public static readonly float[] TextSizes = { 1f, 1.25f, 1.5f };

        /// <summary>Saved settings (loaded on first use).</summary>
        public static GameSettings Current => _current ??= Load();
        private static GameSettings _current;

        // Gameplay
        /// <summary>Show contextual controls and interaction hints.</summary>
        public bool TutorialHints = true;
        /// <summary>Highlight valid cells and the tile under the pointer.</summary>
        public bool TrapPreview = true;
        /// <summary>Show prompts for role changes and pickups.</summary>
        public bool HudNotifications = true;
        /// <summary>Camera shake strength 0 (off) .. 1.</summary>
        public float ScreenShake = 1f;
        // Video
        /// <summary>Index into <see cref="DisplayModes"/>.</summary>
        public int DisplayMode;
        /// <summary>Resolution width/height; 0 = keep the current one.</summary>
        public int Width, Height;
        /// <summary>Vertical sync.</summary>
        public bool VSync = true;
        /// <summary>Index into <see cref="FrameLimits"/>.</summary>
        public int FrameLimit = 1;
        // Audio (0..1)
        /// <summary>Master volume (AudioListener.volume).</summary>
        public float Master = 0.8f;
        /// <summary>Music volume (stored; there is no music mixer group yet).</summary>
        public float Music = 0.65f;
        /// <summary>Sound effects volume (stored; there is no SFX mixer group yet).</summary>
        public float Sfx = 0.85f;
        /// <summary>Silence the game while the window is unfocused.</summary>
        public bool MuteUnfocused;
        // Accessibility
        /// <summary>HUD scale 0.5..1.</summary>
        public float HudScale = 1f;
        /// <summary>Soften nonessential flashes and camera shake.</summary>
        public bool ReduceMotion;
        /// <summary>Colour-vision filter.</summary>
        public bool ColorAssist;
        /// <summary>Strengthen readable foreground cues.</summary>
        public bool HighContrast;
        /// <summary>Index into <see cref="TextSizes"/>.</summary>
        public int TextSize;
        // Language / network
        /// <summary>Show subtitles for narrative lines.</summary>
        public bool Subtitles = true;
        /// <summary>Show connection status in the lobby.</summary>
        public bool NetworkStatus = true;
        /// <summary>Keep disconnect notices visible in co-op.</summary>
        public bool DisconnectNotices = true;

        private static bool _focused = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            _current = null;
            Application.focusChanged -= OnFocus;
            Application.focusChanged += OnFocus;
            Current.Apply();
        }

        private static void OnFocus(bool focused)
        {
            _focused = focused;
            ApplyVolume(Current);
        }

        /// <summary>A copy for editing on the Settings screen.</summary>
        public GameSettings Clone() => (GameSettings)MemberwiseClone();

        /// <summary>Make these the saved settings and apply them.</summary>
        public void Commit()
        {
            _current = Clone();
            _current.Save();
            _current.Apply();
        }

        /// <summary>Distinct resolutions the display offers (falls back to the current one).</summary>
        public static List<Vector2Int> Resolutions()
        {
            var list = new List<Vector2Int>();
            foreach (var r in Screen.resolutions)
            {
                var v = new Vector2Int(r.width, r.height);
                if (!list.Contains(v)) list.Add(v);
            }
            var now = new Vector2Int(Screen.width, Screen.height);
            if (!list.Contains(now)) list.Add(now);
            return list;
        }

        /// <summary>Push the engine-level settings and the runtime <see cref="PlayerOptions"/>.</summary>
        public void Apply()
        {
            ApplyVolume(this);
            PlayerOptions.ShakeScale = Mathf.Clamp01(ScreenShake) * (ReduceMotion ? 0.5f : 1f);
            PlayerOptions.ReduceMotion = ReduceMotion;
            PlayerOptions.TextScale = TextSizes[Mathf.Clamp(TextSize, 0, TextSizes.Length - 1)];
            PlayerOptions.HudScale = Mathf.Clamp(HudScale, 0.5f, 1f);
            PlayerOptions.Music = Mathf.Clamp01(Music);
            PlayerOptions.Sfx = Mathf.Clamp01(Sfx);
            PlayerOptions.RaiseChanged();
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            int limit = FrameLimits[Mathf.Clamp(FrameLimit, 0, FrameLimits.Length - 1)];
            Application.targetFrameRate = limit > 0 ? limit : -1;
            // The editor's game view and a browser page own their window size.
            if (Application.isEditor || Application.platform == RuntimePlatform.WebGLPlayer) return;
            var mode = DisplayMode == 1 ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow;
            int w = Width > 0 ? Width : Screen.width, h = Height > 0 ? Height : Screen.height;
            if (w != Screen.width || h != Screen.height || mode != Screen.fullScreenMode) Screen.SetResolution(w, h, mode);
        }

        private static void ApplyVolume(GameSettings s) =>
            AudioListener.volume = s.MuteUnfocused && !_focused ? 0f : Mathf.Clamp01(s.Master);

        private static GameSettings Load()
        {
            var d = new GameSettings();
            return new GameSettings
            {
                TutorialHints = B("tutorialHints", d.TutorialHints), TrapPreview = B("trapPreview", d.TrapPreview),
                HudNotifications = B("hudNotifications", d.HudNotifications),
                ScreenShake = PlayerPrefs.GetFloat(Prefix + "screenShake", d.ScreenShake),
                TextSize = PlayerPrefs.GetInt(Prefix + "textSize", d.TextSize),
                DisplayMode = PlayerPrefs.GetInt(Prefix + "displayMode", d.DisplayMode),
                Width = PlayerPrefs.GetInt(Prefix + "width", 0), Height = PlayerPrefs.GetInt(Prefix + "height", 0),
                VSync = B("vsync", d.VSync), FrameLimit = PlayerPrefs.GetInt(Prefix + "frameLimit", d.FrameLimit),
                Master = PlayerPrefs.GetFloat(Prefix + "master", d.Master), Music = PlayerPrefs.GetFloat(Prefix + "music", d.Music),
                Sfx = PlayerPrefs.GetFloat(Prefix + "sfx", d.Sfx), MuteUnfocused = B("muteUnfocused", d.MuteUnfocused),
                HudScale = PlayerPrefs.GetFloat(Prefix + "hudScale", d.HudScale), ReduceMotion = B("reduceMotion", d.ReduceMotion),
                ColorAssist = B("colorAssist", d.ColorAssist), HighContrast = B("highContrast", d.HighContrast),
                Subtitles = B("subtitles", d.Subtitles), NetworkStatus = B("networkStatus", d.NetworkStatus),
                DisconnectNotices = B("disconnectNotices", d.DisconnectNotices),
            };
        }

        private void Save()
        {
            SetB("tutorialHints", TutorialHints); SetB("trapPreview", TrapPreview); SetB("hudNotifications", HudNotifications);
            PlayerPrefs.SetFloat(Prefix + "screenShake", ScreenShake); PlayerPrefs.SetInt(Prefix + "textSize", TextSize);
            PlayerPrefs.SetInt(Prefix + "displayMode", DisplayMode);
            PlayerPrefs.SetInt(Prefix + "width", Width); PlayerPrefs.SetInt(Prefix + "height", Height);
            SetB("vsync", VSync); PlayerPrefs.SetInt(Prefix + "frameLimit", FrameLimit);
            PlayerPrefs.SetFloat(Prefix + "master", Master); PlayerPrefs.SetFloat(Prefix + "music", Music);
            PlayerPrefs.SetFloat(Prefix + "sfx", Sfx); SetB("muteUnfocused", MuteUnfocused);
            PlayerPrefs.SetFloat(Prefix + "hudScale", HudScale); SetB("reduceMotion", ReduceMotion);
            SetB("colorAssist", ColorAssist); SetB("highContrast", HighContrast);
            SetB("subtitles", Subtitles); SetB("networkStatus", NetworkStatus); SetB("disconnectNotices", DisconnectNotices);
            PlayerPrefs.Save();
        }

        private static bool B(string key, bool fallback) => PlayerPrefs.GetInt(Prefix + key, fallback ? 1 : 0) != 0;
        private static void SetB(string key, bool value) => PlayerPrefs.SetInt(Prefix + key, value ? 1 : 0);
    }
}
