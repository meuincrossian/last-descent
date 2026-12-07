using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace LastDescent.UI
{
    /// <summary>
    /// Small builder shared by the code-built screens (main menu, guide, settings, in-match screens).
    /// Screens are laid out in the Figma kit's 1280 × 720 coordinates (top-left origin, y down) and scaled by
    /// <see cref="S"/> onto the 1920 × 1080 reference canvas. Every element is anchored to the top-left of its parent.
    /// </summary>
    public static class UiKit
    {
        /// <summary>Kit (1280 × 720) to canvas (1920 × 1080) scale.</summary>
        public const float S = 1.5f;

        // Kit colour variables (Last Descent / PC beta) and the Phase 06 screen colours.
        /// <summary>Kit colour.</summary>
        public static readonly Color DeepVoid = Hex("#0b111a"), Surface = Hex("#131c2b"), Stone = Hex("#26384b"),
            Steel = Hex("#718197"), Mist = Hex("#b4c2c7"), Cream = Hex("#f1e7cd"), Gold = Hex("#eeb640"),
            GoldLo = Hex("#916120"), Danger = Hex("#c87872"), Title = Hex("#ffbd59"), Paper = Hex("#f2ede0"),
            Muted = Hex("#a3b5c9"), Teal = Hex("#61dee0"), ScreenBg = Hex("#0e131d");

        private static TMP_FontAsset _pixel;

        /// <summary>Press Start 2P (the kit's pixel font), or null if missing. Other text uses TMP's default sans.</summary>
        public static TMP_FontAsset PixelFont
        {
            get
            {
                if (_pixel) return _pixel;
                var ttf = Resources.Load<Font>("MainMenu/MenuFont");
                if (ttf) _pixel = TMP_FontAsset.CreateFontAsset(ttf);
                return _pixel;
            }
        }

        /// <summary>Parse "#rrggbb" (or "#rrggbbaa").</summary>
        public static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;

        /// <summary><paramref name="c"/> with alpha <paramref name="a"/>.</summary>
        public static Color A(Color c, float a) => new(c.r, c.g, c.b, a);

        /// <summary>True inside the automated test runner (screens stay hidden).</summary>
        public static bool IsTestRun() => GameObject.Find("Code-based tests runner") != null;

        /// <summary>Add an overlay canvas (1920 × 1080 reference) to <paramref name="go"/>.</summary>
        public static Canvas AddCanvas(GameObject go, int sortingOrder)
        {
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        /// <summary>Create an EventSystem under <paramref name="owner"/> if the scene has none.</summary>
        public static void EnsureEventSystem(Transform owner)
        {
            if (EventSystem.current || UnityEngine.Object.FindAnyObjectByType<EventSystem>()) return;
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            es.transform.SetParent(owner, false);
        }

        // Where keyboard/gamepad navigation starts on the current screen, and the frame UpdateNavigation last ran.
        private static Selectable _entry;
        private static int _navFrame = -1;

        /// <summary>
        /// True while the player drives the UI with keyboard/gamepad navigation; any mouse movement or click clears it.
        /// <see cref="PixelButton"/> shows its Focus look (gold corner brackets) only while this is true.
        /// </summary>
        public static bool Navigating { get; private set; }

        /// <summary>
        /// Make <paramref name="target"/> the screen's keyboard/gamepad entry point. It is selected now only while the
        /// player is <see cref="Navigating"/>; otherwise nothing is selected until the first navigation input
        /// (see <see cref="UpdateNavigation"/>), so mouse users never see a default focus.
        /// </summary>
        public static void Focus(Component target)
        {
            var es = EventSystem.current;
            if (!target || !es) return;
            _entry = target.GetComponent<Selectable>();
            es.SetSelectedGameObject(Navigating ? target.gameObject : null);
        }

        /// <summary>
        /// Switch between pointer and keyboard/gamepad navigation. Call from LateUpdate (after the EventSystem has
        /// processed input) of every screen owner; runs once per frame however many owners call it.
        /// </summary>
        public static void UpdateNavigation()
        {
            if (_navFrame == Time.frameCount) return;
            _navFrame = Time.frameCount;
            var es = EventSystem.current;
            if (!es) return;
            var selected = es.currentSelectedGameObject;

            var mouse = Mouse.current;
            if (mouse != null && (mouse.delta.ReadValue() != Vector2.zero || mouse.leftButton.wasPressedThisFrame))
            {
                SetNavigating(false);
                // A clicked (or keyboard-selected) kit button gives up the selection: no focus look, and Submit can't
                // re-trigger it unseen. Navigation resumes from it. Input fields keep their selection for typing.
                if (selected && selected.TryGetComponent(out PixelButton button))
                {
                    _entry = button;
                    es.SetSelectedGameObject(null);
                }
                return;
            }

            var move = (es.currentInputModule as InputSystemUIInputModule)?.move?.action;
            if (move == null || !move.WasPressedThisFrame()) return;
            bool hasSelection = selected && selected.activeInHierarchy;
            bool canEnter = _entry && _entry.IsActive() && _entry.IsInteractable();
            if (!hasSelection && !canEnter) return; // no UI to navigate (e.g. WASD during play)
            SetNavigating(true);
            if (!hasSelection) es.SetSelectedGameObject(_entry.gameObject);
        }

        private static void SetNavigating(bool value)
        {
            if (Navigating == value) return;
            Navigating = value;
            // Only the selected button can show Focus; redraw it for the new mode.
            var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            if (selected && selected.TryGetComponent(out PixelButton button)) button.Apply();
        }

        /// <summary>Full-bleed layer (stretches over the whole parent), optionally filled with <paramref name="fill"/>.</summary>
        public static RectTransform Layer(Transform parent, string name, Color? fill = null)
        {
            RectTransform r;
            if (fill.HasValue) r = Img(parent, name, fill.Value).rectTransform;
            else { r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent, false); }
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            return r;
        }

        /// <summary>The kit's 1280 × 720 frame (1920 × 1080 canvas units), centred in the parent. Lay screens out inside it.</summary>
        public static RectTransform Frame(Transform parent, string name = "Frame")
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = new Vector2(1280f * S, 720f * S);
            return r;
        }

        /// <summary>Place <paramref name="r"/> at kit position (x, y) with kit size (w, h), relative to its parent's top-left.</summary>
        public static RectTransform Place(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x * S, -y * S);
            r.sizeDelta = new Vector2(w * S, h * S);
            return r;
        }

        /// <summary>Empty container at kit coordinates.</summary>
        public static RectTransform Group(Transform parent, string name, float x, float y, float w, float h)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            return Place(r, x, y, w, h);
        }

        /// <summary>Solid rectangle at kit coordinates.</summary>
        public static Image Box(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            var image = Img(parent, name, color);
            Place(image.rectTransform, x, y, w, h);
            return image;
        }

        /// <summary>Rectangle outline (<paramref name="t"/> kit px thick) at kit coordinates, no fill.</summary>
        public static RectTransform Rim(Transform parent, string name, float x, float y, float w, float h, Color color, float t = 1f)
        {
            var r = Group(parent, name, x, y, w, h);
            Box(r, "Top", 0, 0, w, t, color);
            Box(r, "Bottom", 0, h - t, w, t, color);
            Box(r, "Left", 0, 0, t, h, color);
            Box(r, "Right", w - t, 0, t, h, color);
            return r;
        }

        /// <summary>
        /// Kit panel: <paramref name="fill"/> inside an inner stroke of <paramref name="stroke"/> (kit px).
        /// Children go into the returned rect (same size as the panel).
        /// </summary>
        public static RectTransform Panel(Transform parent, string name, float x, float y, float w, float h,
            Color fill, Color stroke, float strokeWidth = 2f)
        {
            var edge = Box(parent, name, x, y, w, h, stroke).rectTransform;
            var face = Img(edge, "Fill", fill).rectTransform;
            face.anchorMin = Vector2.zero; face.anchorMax = Vector2.one;
            face.offsetMin = new Vector2(strokeWidth * S, strokeWidth * S);
            face.offsetMax = new Vector2(-strokeWidth * S, -strokeWidth * S);
            return edge;
        }

        /// <summary>
        /// Text at kit coordinates and kit font size. <paramref name="pixel"/> = Press Start 2P (titles, labels);
        /// otherwise TMP's default sans stands in for the kit's Inter.
        /// </summary>
        public static TextMeshProUGUI Label(Transform parent, string name, string text, float x, float y, float w, float h,
            float size, Color color, bool pixel = true, TextAlignmentOptions align = TextAlignmentOptions.TopLeft, bool bold = false)
        {
            var t = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            t.transform.SetParent(parent, false);
            if (pixel && PixelFont) t.font = PixelFont;
            t.text = text;
            t.fontSize = size * S;
            t.color = color;
            t.alignment = align;
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            Place(t.rectTransform, x, y, w, h);
            ScaledText.Attach(t);
            return t;
        }

        /// <summary>Kit button at kit coordinates; the label scales with the height like the kit instances.</summary>
        public static PixelButton KitButton(Transform parent, string text, PixelButton.Variant variant,
            float x, float y, float w, float h, Action onClick = null)
        {
            float label = (variant == PixelButton.Variant.Icon ? 14f : PixelButton.KitLabelSize) * h / PixelButton.KitHeight;
            var b = PixelButton.Create(parent, text, text, variant, PixelFont, new Vector2(w * S, h * S), label * S);
            Place((RectTransform)b.transform, x, y, w, h);
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }

        /// <summary>Texture from Resources/MainMenu/<paramref name="name"/> with point filtering, or null.</summary>
        public static Texture2D LoadTexture(string name)
        {
            var tex = Resources.Load<Texture2D>("MainMenu/" + name);
            if (tex) tex.filterMode = FilterMode.Point;
            return tex;
        }

        /// <summary>
        /// Artwork at kit coordinates. <paramref name="cover"/> = Figma FILL (crop to cover the box), otherwise FIT.
        /// </summary>
        public static RawImage Art(Transform parent, string name, Texture2D tex, float x, float y, float w, float h, bool cover = true)
        {
            var box = Group(parent, name, x, y, w, h);
            if (cover) box.gameObject.AddComponent<RectMask2D>();
            var image = new GameObject("Image", typeof(RectTransform)).AddComponent<RawImage>();
            image.transform.SetParent(box, false);
            image.raycastTarget = false;
            if (tex) image.texture = tex; else image.color = Color.clear;
            var fit = image.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = cover ? AspectRatioFitter.AspectMode.EnvelopeParent : AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = tex ? (float)tex.width / tex.height : 16f / 9f;
            return image;
        }

        /// <summary>Gradient direction for <see cref="Shade"/>.</summary>
        public enum Direction { LeftToRight, TopToBottom, Radial }

        /// <summary>
        /// Gradient (kit vignettes) at kit coordinates. <paramref name="stops"/> are evenly spaced colours
        /// (radial: centre → corners).
        /// </summary>
        public static RawImage Shade(Transform parent, string name, float x, float y, float w, float h,
            Direction direction, params Color[] stops)
        {
            const int n = 64;
            bool radial = direction == Direction.Radial;
            var tex = new Texture2D(radial ? n : (direction == Direction.LeftToRight ? n : 1),
                radial ? n : (direction == Direction.LeftToRight ? 1 : n), TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = name,
            };
            for (int i = 0; i < tex.width; i++)
            for (int j = 0; j < tex.height; j++)
            {
                float t = radial
                    ? Mathf.Clamp01(new Vector2((i + 0.5f) / n - 0.5f, (j + 0.5f) / n - 0.5f).magnitude / 0.7071f)
                    : direction == Direction.LeftToRight ? i / (n - 1f) : 1f - j / (n - 1f); // texture rows are bottom-up
                tex.SetPixel(i, j, Sample(stops, t));
            }
            tex.Apply(false, true);
            var image = new GameObject(name, typeof(RectTransform)).AddComponent<RawImage>();
            image.transform.SetParent(parent, false);
            image.texture = tex;
            image.raycastTarget = false;
            Place(image.rectTransform, x, y, w, h);
            return image;
        }

        private static Color Sample(Color[] stops, float t)
        {
            if (stops.Length == 1) return stops[0];
            float f = t * (stops.Length - 1);
            int i = Mathf.Min((int)f, stops.Length - 2);
            return Color.Lerp(stops[i], stops[i + 1], f - i);
        }

        /// <summary>
        /// The Phase 06 in-match dialog (symbols "Match Menu / Phase 2": Pause, Leave Room, Connection Error):
        /// 504 × <paramref name="h"/> panel with a 2 px stroke, PS2P title (20) and body (12). Buttons go at y = 87.
        /// </summary>
        public static RectTransform Dialog(Transform parent, string name, float x, float y, float h, Color stroke,
            string title, Color titleColor, string body, out TextMeshProUGUI titleText, out TextMeshProUGUI bodyText)
        {
            var panel = Panel(parent, name, x, y, 504f, h, Surface, stroke);
            titleText = Label(panel, "Title", title, 22f, 22f, 464f, 20f, 20f, titleColor);
            bodyText = Label(panel, "Body", body, 22f, 54f, 464f, 21f, 12f, Hex("#f1eaf2"));
            return panel;
        }

        private static Image Img(Transform parent, string name, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }
    }
}
