using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static LastDescent.UI.UiKit;

namespace LastDescent.UI
{
    /// <summary>
    /// Settings, kit Phase 06 "Screen / setting_gameplay|video|audio|controls|accessibility|language|network":
    /// category list on the left, up to four rows (title, description, toggle / select / slider / keycaps) on the right,
    /// BACK · RESET DEFAULTS · APPLY at the bottom. Edits a copy of <see cref="GameSettings.Current"/>;
    /// APPLY saves and applies it, BACK discards unsaved edits.
    /// </summary>
    public sealed class SettingsScreen
    {
        private static readonly string[] Tabs = { "Gameplay", "Video", "Audio", "Controls", "Accessibility", "Language", "Co-op / Network" };
        private static readonly Color PanelFill = Hex("#0c131d"), PanelLine = Hex("#384a63"), Field = Hex("#1a2636"),
            Heading = Hex("#5ed4de"), Desc = Hex("#a3b5c9"), Bright = Hex("#f2eee3"), Off = Hex("#b5c2d6");

        private readonly Action _back;
        private readonly List<(Image fill, Image edge, Image mark, TextMeshProUGUI label)> _tabs = new();
        private GameSettings _edit;
        private RectTransform _values;
        private int _tab;
        private Selectable _firstTab;

        /// <summary>Root of the screen (inactive until <see cref="Open"/>).</summary>
        public RectTransform Root { get; }

        /// <summary>Build the screen (hidden) under <paramref name="parent"/>; <paramref name="back"/> runs on BACK.</summary>
        public SettingsScreen(Transform parent, Action back)
        {
            _back = back;
            Root = Layer(parent, "Settings", Hex("#0e1624"));
            Root.GetComponent<Image>().raycastTarget = true;
            var f = Frame(Root);
            Shade(f, "Tint", 0, 0, 1280, 720, Direction.TopToBottom, Hex("#0b1422"), Hex("#0b1422"), Hex("#192a40"));
            Box(f, "Action bar", 0, 606, 1280, 114, Hex("#090e17"));
            Box(f, "Accent", 54, 31, 52, 3, Title);
            Label(f, "Eyebrow", "LAST DESCENT / OPTIONS", 54, 43, 1170, 20, 14, Title);
            Label(f, "Heading", "SETTINGS", 54, 80, 1170, 40, 29, Bright);
            Label(f, "Lead", "Configure the game for your screen, input and co-op session.", 54, 136, 1170, 25, 18, Desc, false);

            var categories = Panel(f, "Categories", 54, 184, 294, 412, PanelFill, PanelLine);
            Box(categories, "Top rule", 2, 2, 290, 3, PanelLine);
            for (int i = 0; i < Tabs.Length; i++)
            {
                int index = i;
                var edge = Box(categories, Tabs[i], 14, 16 + 53 * i, 266, 46, Hex("#598c9c"));
                edge.raycastTarget = true;
                var fill = Img(edge.transform, "Fill", 2f);
                var mark = Box(edge.transform, "Selected mark", 0, 0, 3, 46, Teal);
                var label = Label(edge.transform, "Label", Tabs[i], 20, 10, 234, 25, 18, Off, false, bold: true);
                var button = edge.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() => ShowTab(index));
                if (i == 0) _firstTab = button;
                _tabs.Add((fill, edge, mark, label));
            }

            _values = Panel(f, "Setting values", 372, 184, 854, 412, PanelFill, PanelLine);

            KitButton(f, "BACK", PixelButton.Variant.Secondary, 54, 625, 224, 54, () => _back());
            KitButton(f, "RESET DEFAULTS", PixelButton.Variant.Secondary, 754, 625, 224, 54, () =>
            {
                _edit = new GameSettings();
                ShowTab(_tab);
            });
            KitButton(f, "APPLY", PixelButton.Variant.Primary, 1002, 625, 224, 54, () => _edit.Commit());
            Root.gameObject.SetActive(false);
        }

        /// <summary>Show the screen with the saved settings on the Gameplay tab.</summary>
        public void Open()
        {
            _edit = GameSettings.Current.Clone();
            Root.gameObject.SetActive(true);
            ShowTab(0);
            Focus(_firstTab);
        }

        private void ShowTab(int index)
        {
            _tab = index;
            for (int i = 0; i < _tabs.Count; i++)
            {
                bool on = i == index;
                var t = _tabs[i];
                t.edge.color = on ? Hex("#598c9c") : Hex("#111a28");
                t.fill.color = on ? Hex("#223040") : Hex("#111a28");
                t.mark.enabled = on;
                t.label.color = on ? Bright : Off;
            }
            // Rebuild the right panel (keep its stroke fill, drop the old rows).
            var face = _values.GetChild(0);
            for (int i = face.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(face.GetChild(i).gameObject);
            var p = (RectTransform)face;
            Box(p, "Top rule", 0, 0, 850, 3, Teal);
            Label(p, "Title", Tabs[index].ToUpperInvariant(), 24, 24, 780, 24, 17, Heading);
            var s = _edit;
            switch (index)
            {
                case 0:
                    Toggle(p, 0, "Tutorial hints", "Show contextual controls and interaction hints.", () => s.TutorialHints, v => s.TutorialHints = v);
                    Toggle(p, 1, "Trap placement preview", "Highlight valid cells and the tile under the pointer.", () => s.TrapPreview, v => s.TrapPreview = v);
                    Toggle(p, 2, "HUD notifications", "Show prompts for role changes and pickups.", () => s.HudNotifications, v => s.HudNotifications = v);
                    Slider(p, 3, "Screen shake", "Scale camera shake from hits and explosions.", 0f, 1f, () => s.ScreenShake, v => s.ScreenShake = v);
                    break;
                case 1:
                    Select(p, 0, "Display mode", "Choose how the game is shown on the desktop.", GameSettings.DisplayModes,
                        () => s.DisplayMode, v => s.DisplayMode = v);
                    var res = GameSettings.Resolutions();
                    var names = res.ConvertAll(r => $"{r.x} × {r.y}").ToArray();
                    Select(p, 1, "Resolution", "Set the game window resolution.", names,
                        () => Mathf.Max(0, res.IndexOf(new Vector2Int(s.Width > 0 ? s.Width : Screen.width, s.Height > 0 ? s.Height : Screen.height))),
                        v => { s.Width = res[v].x; s.Height = res[v].y; });
                    Toggle(p, 2, "Vertical sync", "Toggle synchronization with the display.", () => s.VSync, v => s.VSync = v);
                    Select(p, 3, "Framerate limit", "Choose the maximum rendered framerate.",
                        Array.ConvertAll(GameSettings.FrameLimits, l => l > 0 ? $"{l} FPS" : "Unlimited"), () => s.FrameLimit, v => s.FrameLimit = v);
                    break;
                case 2:
                    Slider(p, 0, "Master volume", "Adjust the overall game volume.", 0f, 1f, () => s.Master, v => s.Master = v);
                    Slider(p, 1, "Music", "Control background music.", 0f, 1f, () => s.Music, v => s.Music = v);
                    Slider(p, 2, "Sound effects", "Adjust combat, UI and environmental sounds.", 0f, 1f, () => s.Sfx, v => s.Sfx = v);
                    Toggle(p, 3, "Mute when unfocused", "Silence the game when switching windows.", () => s.MuteUnfocused, v => s.MuteUnfocused = v);
                    break;
                case 3:
                    Select(p, 0, "Input preset", "Switch between available input device profiles.", new[] { "Keyboard / Mouse" }, () => 0, _ => { });
                    Keys(p, 1, "Move", "Four-direction movement.", "W", "A", "S", "D");
                    Keys(p, 2, "Personal skill / Heal", "Use your skill or drink a healing potion.", "SHIFT", "H");
                    Keys(p, 3, "Equipment / Trap placement", "Select slot and confirm or cancel a placement.", "1–4", "LMB", "RMB");
                    break;
                case 4:
                    Slider(p, 0, "HUD scale", "Adjust the size of persistent UI.", 0.5f, 1f, () => s.HudScale, v => s.HudScale = v);
                    Toggle(p, 1, "Reduce motion", "Soften flashes and camera shake, skip hit-stop.", () => s.ReduceMotion, v => s.ReduceMotion = v);
                    Toggle(p, 2, "Color assistance", "Choose a color-vision filter preset.", () => s.ColorAssist, v => s.ColorAssist = v);
                    Toggle(p, 3, "High contrast prompts", "Strengthen readable foreground cues.", () => s.HighContrast, v => s.HighContrast = v);
                    break;
                case 5:
                    Select(p, 0, "Interface language", "Change the language of menus and HUD text.", new[] { "English" }, () => 0, _ => { });
                    Toggle(p, 1, "Subtitles", "Show subtitles for narrative lines.", () => s.Subtitles, v => s.Subtitles = v);
                    Select(p, 2, "Text size", "Enlarge menu and HUD text where it fits.",
                        Array.ConvertAll(GameSettings.TextSizes, k => $"{Mathf.RoundToInt(k * 100f)}%"), () => s.TextSize, v => s.TextSize = v);
                    break;
                default:
                    Select(p, 0, "Join method", "Share a room code with your teammate to play together.", new[] { "Room code" }, () => 0, _ => { });
                    Toggle(p, 1, "Network status", "Show connection status in the lobby.", () => s.NetworkStatus, v => s.NetworkStatus = v);
                    Toggle(p, 2, "Disconnect handling", "Keep disconnect notices visible in co-op.", () => s.DisconnectNotices, v => s.DisconnectNotices = v);
                    break;
            }
        }

        // ---------------- Rows (kit row pitch 72 px, value box 275 × 39 at x = 552) ----------------

        private static RectTransform Row(RectTransform p, int row, string title, string desc)
        {
            float y = 72 * row;
            Box(p, "Divider", 22, 62 + y, 805, 1, Hex("#29374a"));
            Label(p, title, title, 24, 70 + y, 442, 26, 19, Hex("#f2ede0"), false, bold: true);
            Label(p, title + " info", desc, 24, 99 + y, 495, 21, 15, Desc, false);
            return Group(p, "Value / " + title, 550, 73 + y, 275, 39);
        }

        private static void Toggle(RectTransform p, int row, string title, string desc, Func<bool> get, Action<bool> set)
        {
            var v = Row(p, row, title, desc);
            var state = Label(v, "State", "", 113, 10, 64, 18, 13, Teal, align: TextAlignmentOptions.TopRight);
            var track = Box(v, "Toggle track", 196, 5, 72, 29, PanelLine);
            track.raycastTarget = true;
            var trackFill = Img(track.transform, "Fill", 1f);
            var knob = Box(track.transform, "Toggle knob", 0, 5, 20, 19, Teal);
            void Refresh()
            {
                bool on = get();
                state.text = on ? "ON" : "OFF";
                state.color = on ? Teal : Off;
                track.color = on ? Teal : PanelLine;
                trackFill.color = on ? Hex("#16545e") : Hex("#1c2638");
                knob.color = on ? Teal : Off;
                knob.rectTransform.anchoredPosition = new Vector2((on ? 46f : 6f) * S, -5f * S);
            }
            var button = track.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => { set(!get()); Refresh(); });
            Refresh();
        }

        private static void Select(RectTransform p, int row, string title, string desc, string[] options, Func<int> get, Action<int> set)
        {
            var v = Row(p, row, title, desc);
            var field = Box(v, "Select field", 6, 3, 262, 33, PanelLine);
            field.raycastTarget = true;
            Img(field.transform, "Fill", 1f).color = Field;
            var value = Label(field.transform, "Value", "", 10, 7, 219, 21, 15, Bright, false, bold: true);
            Label(field.transform, "Arrow", "▾", 231, 3, 22, 25, 18, Teal, false, TextAlignmentOptions.Top, true);
            void Refresh() => value.text = options[Mathf.Clamp(get(), 0, options.Length - 1)];
            // Clicking (or Submit on a gamepad) steps to the next option.
            var button = field.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.interactable = options.Length > 1;
            button.onClick.AddListener(() => { set((get() + 1) % options.Length); Refresh(); });
            Refresh();
        }

        private static void Slider(RectTransform p, int row, string title, string desc, float min, float max, Func<float> get, Action<float> set)
        {
            var v = Row(p, row, title, desc);
            var area = Group(v, "Slider", 5, 11, 191, 15);
            var track = Box(area, "Slider track", 0, 5, 191, 5, PanelLine);
            var fillArea = Group(area, "Fill Area", 0, 5, 191, 5);
            var fill = Img(fillArea, "Slider fill", 0f);
            fill.color = Teal;
            var handleArea = Group(area, "Handle Area", 0, 0, 191, 15);
            var handle = Img(handleArea, "Slider handle", 0f);
            handle.color = Bright;
            handle.raycastTarget = true;
            handle.rectTransform.sizeDelta = new Vector2(9f * S, 0f);
            var percent = Label(v, "Value", "", 205, 9, 62, 21, 15, Title, false, TextAlignmentOptions.TopRight, true);

            var slider = area.gameObject.AddComponent<Slider>();
            slider.transition = Selectable.Transition.None;
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = get();
            percent.text = $"{Mathf.RoundToInt(get() * 100f)}%";
            slider.onValueChanged.AddListener(x => { set(x); percent.text = $"{Mathf.RoundToInt(x * 100f)}%"; });
            track.raycastTarget = true; // clicks on the track move the handle
        }

        private static void Keys(RectTransform p, int row, string title, string desc, params string[] keys)
        {
            var v = Row(p, row, title, desc);
            float right = 268f;
            for (int i = keys.Length - 1; i >= 0; i--)
            {
                float w = keys[i].Length <= 1 ? 36f : keys[i].Length <= 3 ? 39f : 57f;
                right -= w;
                var cap = Box(v, "Keycap " + keys[i], right, 4, w, 30, PanelLine);
                Img(cap.transform, "Fill", 1f).color = Field;
                Label(cap.transform, "Key", keys[i], 0, 8, w, 14, 10, Bright, align: TextAlignmentOptions.Top);
                right -= 8f;
            }
        }

        // Child image inset by <paramref name="inset"/> kit px (0 = fill the parent).
        private static Image Img(Transform parent, string name, float inset)
        {
            var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.raycastTarget = false;
            var r = image.rectTransform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(inset * S, inset * S); r.offsetMax = new Vector2(-inset * S, -inset * S);
            return image;
        }
    }
}
