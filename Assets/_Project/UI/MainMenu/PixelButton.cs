using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LastDescent.UI
{
    /// <summary>
    /// Pixel button from the Last Descent UI kit (Figma "LD / UI Kit / Phase 01", 02 Components / LD/Button).
    /// Built in code: an Edge frame, a Bevel strip at the bottom, the Face, a one-line Highlight under the top edge
    /// and the Label. Each Selectable state (normal, hover, focus, pressed, disabled) plus Busy recolours those
    /// parts from the kit's Button/Production palette, so no sprites are needed.
    /// </summary>
    public class PixelButton : Button
    {
        /// <summary>Kit variant.</summary>
        public enum Variant { Primary, Secondary }

        /// <summary>One state's colours: Face, Edge, Highlight, Bevel, Label.</summary>
        private readonly struct Look
        {
            public readonly Color Face, Edge, Highlight, Bevel, Label;
            public Look(string face, string edge, string highlight, string bevel, string label)
            {
                Face = Hex(face); Edge = Hex(edge); Highlight = Hex(highlight); Bevel = Hex(bevel); Label = Hex(label);
            }
        }

        // Button/Production/* variables from the kit. Missing Label values fall back to the kit's text colours.
        private static readonly Look[] PrimaryLooks =
        {
            new("#e8a93b", "#ffdb81", "#fff0aa", "#815019", "#211608"), // Normal
            new("#ffda80", "#fff2bb", "#fffbe0", "#b07a25", "#261907"), // Hover
            new("#94641d", "#f4bb53", "#ffde91", "#54350f", "#211608"), // Focus (kit "Selected")
            new("#8c591b", "#e7a83c", "#f6cb70", "#4e3010", "#211608"), // Pressed
            new("#243445", "#526980", "#6c8096", "#172334", "#92a4b7"), // Disabled
            new("#34475c", "#8299b0", "#a6b9c9", "#1a2636", "#e2eaf0"), // Busy
        };

        private static readonly Look[] SecondaryLooks =
        {
            new("#17212f", "#8d9db3", "#bcc9d7", "#293748", "#f1e7cd"),
            new("#2c4053", "#a8bacb", "#d6e3ed", "#324459", "#fff7df"),
            new("#2b3c4d", "#daa348", "#ffdc88", "#283140", "#fff7df"),
            new("#101a28", "#6d849b", "#98aabe", "#080e18", "#e4dfd3"),
            new("#1c2837", "#495b72", "#667a90", "#141d2b", "#8496aa"),
            new("#26384a", "#70889f", "#a1b6c8", "#182539", "#e2eaf0"),
        };

        private const float EdgeWidth = 3f, BevelHeight = 5f, HighlightHeight = 2f;

        private Variant _variant;
        private Image _edge, _bevel, _face, _highlight;
        private TextMeshProUGUI _label;
        private bool _busy;
        private SelectionState _state;

        /// <summary>Label text.</summary>
        public string Text { get => _label ? _label.text : ""; set { if (_label) _label.text = value; } }

        /// <summary>Busy: shows the kit's Busy look (e.g. while connecting). The owner also turns off <see cref="Selectable.interactable"/>.</summary>
        public bool Busy
        {
            get => _busy;
            set { _busy = value; Apply(true); }
        }

        /// <summary>Create a button under <paramref name="parent"/>.</summary>
        public static PixelButton Create(Transform parent, string name, string text, Variant variant, TMP_FontAsset font,
            Vector2 size, float fontSize)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            ((RectTransform)go.transform).sizeDelta = size;
            var edge = go.AddComponent<Image>();
            var button = go.AddComponent<PixelButton>();
            button._variant = variant;
            button._edge = edge;
            button.targetGraphic = edge;
            button.transition = Transition.None; // colours are applied in DoStateTransition
            button._bevel = Part(go.transform, "Bevel", EdgeWidth, EdgeWidth, EdgeWidth, EdgeWidth);
            button._face = Part(go.transform, "Face", EdgeWidth, EdgeWidth + BevelHeight, EdgeWidth, EdgeWidth);
            button._highlight = Part(button._face.transform, "Highlight", 0f, 0f, 0f, 0f);
            var hl = button._highlight.rectTransform;
            hl.anchorMin = new Vector2(0f, 1f); hl.anchorMax = Vector2.one;
            hl.offsetMin = new Vector2(2f, -HighlightHeight - 2f); hl.offsetMax = new Vector2(-2f, -2f);

            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(button._face.transform, false);
            var lr = (RectTransform)labelGo.transform;
            lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = new Vector2(8f, 0f); lr.offsetMax = new Vector2(-8f, 0f);
            button._label = labelGo.AddComponent<TextMeshProUGUI>();
            if (font) button._label.font = font;
            button._label.fontSize = fontSize;
            button._label.alignment = TextAlignmentOptions.Center;
            button._label.raycastTarget = false;
            button._label.text = text;
            button.Apply(true);
            return button;
        }

        private static Image Part(Transform parent, string name, float left, float bottom, float right, float top)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(left, bottom); r.offsetMax = new Vector2(-right, -top);
            var image = go.AddComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        /// <inheritdoc/>
        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            _state = state;
            Apply(instant);
        }

        private void Apply(bool instant)
        {
            // Setting transition in Create() calls DoStateTransition before the parts exist.
            if (!_edge || !_bevel || !_face || !_highlight || !_label) return;
            int index = _busy ? 5 : _state switch
            {
                SelectionState.Highlighted => 1,
                SelectionState.Selected => 2,
                SelectionState.Pressed => 3,
                SelectionState.Disabled => 4,
                _ => 0,
            };
            var look = (_variant == Variant.Primary ? PrimaryLooks : SecondaryLooks)[index];
            _edge.color = look.Edge;
            _bevel.color = look.Bevel;
            _face.color = look.Face;
            _highlight.color = look.Highlight;
            _label.color = look.Label;
            // Pressed: the face sinks into the bevel.
            var face = _face.rectTransform;
            face.offsetMin = new Vector2(EdgeWidth, EdgeWidth + (index == 3 ? 1f : BevelHeight));
            face.offsetMax = new Vector2(-EdgeWidth, -EdgeWidth - (index == 3 ? BevelHeight - 1f : 0f));
        }

        private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
    }
}
