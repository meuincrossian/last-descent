using System.Collections;
using System.Collections.Generic;
using LastDescent.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LastDescent.UI
{
    /// <summary>
    /// Pixel button from the Last Descent UI kit (Figma "LD / UI Kit / Phase 01", 02 Components / LD/Button).
    /// The kit draws each button on a 54 px tall grid (text buttons 224 × 54, icon buttons 54 × 54): a dark outline,
    /// the Edge, the Bevel showing 4 px under the Face, a 2 px Highlight along the top and left, and stepped (notched)
    /// corners. Those layers are painted once per variant and state into a small 54 × 54 texture that is 9-sliced
    /// horizontally, so any width keeps the exact corner shape and the whole button scales with its height.
    /// States: normal, hover, focus (keyboard/gamepad selection while <see cref="UiKit.Navigating"/>, gold corner
    /// brackets), pressed (label sinks 2 px; held briefly after activation), disabled, plus the owner-driven
    /// <see cref="Busy"/>, <see cref="Selected"/> and <see cref="Locked"/>.
    /// </summary>
    public class PixelButton : Button
    {
        /// <summary>Kit variant. <see cref="Icon"/> is the square button (same colours as Secondary).</summary>
        public enum Variant { Primary, Secondary, Icon }

        private enum Look { Normal, Hover, Focus, Pressed, Disabled, Busy, Selected, Locked }

        /// <summary>Kit height of a button in its own pixels; everything below is measured on this grid.</summary>
        public const float KitHeight = 54f;
        /// <summary>Kit label size of a text button (Press Start 2P, on the 54 px grid).</summary>
        public const float KitLabelSize = 12f;

        private const int Tex = 54, Border = 18;
        private static readonly Color32 Outline = new(0x0c, 0x12, 0x1f, 0xff), Ring = new(0xff, 0xdb, 0x81, 0xff);

        // Kit colours per look: Face, Edge, Highlight, Bevel, Label (Button/Production/* variables and the symbols).
        private static readonly string[,] PrimaryColors =
        {
            { "#e8a93b", "#ffdb81", "#fff0aa", "#815019", "#211608" }, // Normal
            { "#ffda80", "#fff2bb", "#fffbe0", "#b07a25", "#261907" }, // Hover
            { "#243648", "#b5c5d5", "#dbe5ed", "#0a111d", "#fff0d1" }, // Focus (+ gold corner brackets)
            { "#8c591b", "#e7a83c", "#f6cb70", "#4e3010", "#fff0d1" }, // Pressed
            { "#243445", "#526980", "#6c8096", "#172334", "#92a4b7" }, // Disabled
            { "#34475c", "#8299b0", "#a6b9c9", "#172334", "#e2eaf0" }, // Busy
            { "#94641d", "#f4bb53", "#ffde91", "#54350f", "#fff0d1" }, // Selected
            { "#222531", "#697487", "#8895a5", "#141825", "#c0c9d5" }, // Locked
        };

        private static readonly string[,] SecondaryColors =
        {
            { "#17212f", "#8d9db3", "#bcc9d7", "#293748", "#fff0d1" },
            { "#2c4053", "#a8bacb", "#d6e3ed", "#324459", "#fff7df" },
            { "#263748", "#bac8d7", "#e1eaf1", "#182536", "#fff0d1" },
            { "#101a28", "#6d849b", "#98aabe", "#080e18", "#e4dfd3" },
            { "#1c2837", "#495b72", "#667a90", "#141d2b", "#8496aa" },
            { "#26384a", "#70889f", "#a1b6c8", "#182539", "#e2eaf0" },
            { "#2b3c4d", "#daa348", "#ffdc88", "#283140", "#fff0d1" },
            { "#202734", "#626f83", "#8895a5", "#151d2c", "#aebac8" },
        };

        private static readonly Dictionary<int, Sprite> Sprites = new();

        private Variant _variant;
        private Image _art;
        private TextMeshProUGUI _label, _lock;
        private string _text = "";
        private float _fontSize;
        private bool _busy, _selected, _locked, _held;
        private SelectionState _state;
        private Coroutine _hold;

        /// <summary>Label text (for icon buttons: the symbol, e.g. "?").</summary>
        public string Text { get => _text; set { _text = value ?? ""; Apply(); } }

        /// <summary>Busy: the kit's Busy look (e.g. while connecting). The owner also turns off <see cref="Selectable.interactable"/>.</summary>
        public bool Busy { get => _busy; set { _busy = value; Apply(); } }

        /// <summary>Selected: the kit's gold "chosen" look (an active option or tab), independent of keyboard focus.</summary>
        public bool Selected { get => _selected; set { _selected = value; Apply(); } }

        /// <summary>Locked: the kit's Locked look with a LOCK tag. The owner also turns off <see cref="Selectable.interactable"/>.</summary>
        public bool Locked { get => _locked; set { _locked = value; Apply(); } }

        /// <summary>
        /// Create a button under <paramref name="parent"/>. <paramref name="size"/> is in canvas units; the kit artwork
        /// scales with its height. <paramref name="fontSize"/> is the label size in canvas units
        /// (kit: <see cref="KitLabelSize"/> × height / <see cref="KitHeight"/>).
        /// </summary>
        public static PixelButton Create(Transform parent, string name, string text, Variant variant, TMP_FontAsset font,
            Vector2 size, float fontSize)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            ((RectTransform)go.transform).sizeDelta = size;
            var art = go.AddComponent<Image>();
            art.type = Image.Type.Sliced;
            var button = go.AddComponent<PixelButton>();
            button._variant = variant;
            button._art = art;
            button._text = text ?? "";
            button._fontSize = fontSize;
            button.targetGraphic = art;
            button.transition = Transition.None; // the look is applied in DoStateTransition
            button._label = Label(go.transform, "Label", font, fontSize);
            button._lock = Label(go.transform, "Lock", font, fontSize * 8f / KitLabelSize);
            button._lock.alignment = TextAlignmentOptions.Right;
            button.Apply();
            return button;
        }

        private static TextMeshProUGUI Label(Transform parent, string name, TMP_FontAsset font, float size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            var label = go.AddComponent<TextMeshProUGUI>();
            if (font) label.font = font;
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
        }

        /// <inheritdoc/>
        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            _state = state;
            Apply();
        }

        /// <inheritdoc/>
        public override void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left && IsActive() && IsInteractable()) Click();
            base.OnPointerClick(eventData); // runs onClick: the next screen is shown in this same frame
            // Like Button.OnSubmit for Enter: keep the Pressed look a moment instead of dropping to Hover/Normal.
            if (eventData.button == PointerEventData.InputButton.Left && IsActive() && IsInteractable())
            {
                if (_hold != null) StopCoroutine(_hold);
                _hold = StartCoroutine(HoldPressed());
            }
        }

        /// <inheritdoc/>
        public override void OnSubmit(BaseEventData eventData)
        {
            if (IsActive() && IsInteractable()) Click();
            base.OnSubmit(eventData);
        }

        // UI click sound (2D, so the position does not matter).
        private static void Click() => SoundEvents.Play(SoundId.UiClick, Vector2.zero);

        private IEnumerator HoldPressed()
        {
            _held = true;
            Apply();
            yield return new WaitForSecondsRealtime(colors.fadeDuration);
            _held = false;
            Apply();
        }

        /// <inheritdoc/>
        protected override void OnDisable()
        {
            _held = false; // the hold coroutine stops with the object
            base.OnDisable();
        }

        /// <inheritdoc/>
        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            Apply();
        }

        /// <summary>Redraw the current look (also when <see cref="UiKit.Navigating"/> changes).</summary>
        internal void Apply()
        {
            // Setting transition in Create() calls DoStateTransition before the parts exist.
            if (!_art || !_label || !_lock) return;
            var look = _locked ? Look.Locked : _busy ? Look.Busy : _state switch
            {
                SelectionState.Disabled => Look.Disabled,
                SelectionState.Pressed => Look.Pressed,
                _ when _held => Look.Pressed,
                _ when _selected => Look.Selected,
                SelectionState.Highlighted => Look.Hover,
                SelectionState.Selected when UiKit.Navigating => Look.Focus,
                _ => Look.Normal,
            };
            var colors = _variant == Variant.Primary ? PrimaryColors : SecondaryColors;
            _art.sprite = SpriteFor(_variant == Variant.Primary ? 0 : 1, look, colors);

            // One kit pixel = u canvas units; the sliced border (18 kit px) and the bevel scale with the height.
            float u = Mathf.Max(0.01f, ((RectTransform)transform).rect.height / KitHeight);
            _art.pixelsPerUnitMultiplier = 1f / u;

            bool icon = _variant == Variant.Icon;
            _label.color = _lock.color = Hex(colors[(int)look, 4]);
            _label.text = icon && look == Look.Locked ? "LOCK" : icon && look == Look.Busy ? "..." : _text;
            _label.fontSize = icon && look == Look.Locked ? _fontSize * 9f / 14f : _fontSize;
            // Kit label box: 14 px tall at y = 20 (22 when pressed); locked text buttons shift it 20 px left for the tag.
            float down = look == Look.Pressed ? 2f * u : 0f, left = !icon && look == Look.Locked ? 40f * u : 0f;
            _label.rectTransform.offsetMin = new Vector2(8f * u, -down);
            _label.rectTransform.offsetMax = new Vector2(-8f * u - left, -down);
            _lock.gameObject.SetActive(!icon && look == Look.Locked);
            _lock.text = "LOCK";
            _lock.rectTransform.offsetMin = new Vector2(0f, 0f);
            _lock.rectTransform.offsetMax = new Vector2(-36f * u, 0f);
        }

        // ---------------- Kit artwork ----------------

        private static Sprite SpriteFor(int palette, Look look, string[,] colors)
        {
            int key = palette * 16 + (int)look;
            if (Sprites.TryGetValue(key, out var sprite) && sprite) return sprite;

            var px = new Color32[Tex * Tex];
            int i = (int)look;
            Stepped(px, 0, 0, Tex, Tex, Outline);
            Stepped(px, 1, 1, Tex - 2, 49, Hex(colors[i, 1]));  // Edge (its bottom leaves 4 px of outline as the drop)
            Stepped(px, 4, 4, Tex - 8, 43, Hex(colors[i, 3]));  // Bevel
            Stepped(px, 5, 5, Tex - 10, 38, Hex(colors[i, 0])); // Face (bevel shows 4 px below it)
            var hi = (Color32)Hex(colors[i, 2]);
            Fill(px, 12, 4, Tex - 24, 2, hi);                    // Highlight: top line…
            Fill(px, 5, 12, 2, 26, hi);                          // …and left line
            if (look == Look.Focus)
            {
                // Gold corner brackets (13 px arms, 3 px thick) around a 48 × 49 box at (3, 2).
                const int x = 3, y = 2, w = Tex - 6, h = 49, arm = 13, t = 3;
                Fill(px, x, y, arm, t, Ring); Fill(px, x, y, t, arm, Ring);
                Fill(px, x + w - arm, y, arm, t, Ring); Fill(px, x + w - t, y, t, arm, Ring);
                Fill(px, x, y + h - t, arm, t, Ring); Fill(px, x, y + h - arm, t, arm, Ring);
                Fill(px, x + w - arm, y + h - t, arm, t, Ring); Fill(px, x + w - t, y + h - arm, t, arm, Ring);
            }

            var tex = new Texture2D(Tex, Tex, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = $"PixelButton {palette} {look}",
            };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            sprite = Sprite.Create(tex, new Rect(0, 0, Tex, Tex), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(Border, 0, Border, 0));
            Sprites[key] = sprite;
            return sprite;
        }

        // The kit's stepped corner: rows 0-2 are inset 8 px, rows 3-6 inset 4 px (same at the bottom).
        private static void Stepped(Color32[] px, int x, int y, int w, int h, Color32 c)
        {
            Fill(px, x + 8, y, w - 16, h, c);
            Fill(px, x + 4, y + 3, w - 8, h - 6, c);
            Fill(px, x, y + 7, w, h - 14, c);
        }

        // Fill a rect given in kit (top-down) coordinates; textures are bottom-up.
        private static void Fill(Color32[] px, int x, int y, int w, int h, Color32 c)
        {
            for (int row = y; row < y + h; row++)
            for (int col = x; col < x + w; col++)
                px[(Tex - 1 - row) * Tex + col] = c;
        }

        private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
    }
}
