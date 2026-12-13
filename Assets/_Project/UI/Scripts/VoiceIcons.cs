using LastDescent.Net;
using UnityEngine;
using UnityEngine.UI;

namespace LastDescent.UI
{
    /// <summary>
    /// Two voice chat buttons in the bottom-right corner while the player is in an online room: the mic (talk on/off,
    /// also the V key) and the headset (hear the teammate on/off, Discord style). Off = grey with a red slash.
    /// Pixel icons are drawn in code so no art files are needed. Reads and toggles <see cref="VoiceChat"/> only.
    /// </summary>
    public class VoiceIcons : MonoBehaviour
    {
        private const int Size = 64;      // button size in reference pixels (1920x1080)
        private const int Margin = 24;

        // 16x16 pixel art: '#' = icon, '.' = empty.
        private static readonly string[] MicArt =
        {
            "......####......", ".....######.....", ".....######.....", ".....######.....",
            ".....######.....", ".....######.....", ".....######.....", "...#.######.#...",
            "...#..####..#...", "...##......##...", "....##....##....", "......####......",
            ".......##.......", ".......##.......", ".....######.....", "................",
        };
        private static readonly string[] HeadsetArt =
        {
            "................", ".....######.....", "...##......##...", "..#..........#..",
            ".#............#.", ".#............#.", ".#............#.", "###..........###",
            "####........####", "####........####", "####........####", "####........####",
            "###..........###", "................", "................", "................",
        };

        private static readonly Color On = new(1f, 0.85f, 0.4f);      // kit gold
        private static readonly Color Off = new(0.55f, 0.58f, 0.66f);
        private static readonly Color Slash = new(1f, 0.25f, 0.25f);
        private static readonly Color Frame = new(0.05f, 0.07f, 0.11f, 0.85f);

        private Canvas _canvas;
        private Image _micIcon, _headsetIcon, _micSlash, _headsetSlash;
        private Text _status;
        private VoiceChat _voice;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            var go = new GameObject(nameof(VoiceIcons));
            DontDestroyOnLoad(go);
            go.AddComponent<VoiceIcons>();
        }

        private void Awake()
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 11; // just above the HUD
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            Sprite slash = Draw(SlashArt());
            (_headsetIcon, _headsetSlash) = Button("Headset", Draw(HeadsetArt), slash, -Margin, () => _voice?.ToggleHeadset());
            (_micIcon, _micSlash) = Button("Mic", Draw(MicArt), slash, -Margin - Size - 12, () => _voice?.ToggleMic());
            _status = StatusLabel();
            _canvas.enabled = false;
        }

        private void Update()
        {
            _voice = VoiceChat.Instance;
            // Shown for the whole online room, so a failed or pending connection is visible instead of silent.
            bool show = _voice && _voice.InRoom;
            if (_canvas.enabled != show) _canvas.enabled = show;
            if (!show) return;
            bool live = _voice.InChannel;
            Paint(_micIcon, _micSlash, live && _voice.State.Transmitting);
            Paint(_headsetIcon, _headsetSlash, live && _voice.State.HeadsetOn);
            string text = live
                ? (_voice.MicBlocked ? "MIC BLOCKED - ALLOW IT IN THE BROWSER, RELOAD (YOU CAN HEAR)"
                    : _voice.State.Transmitting ? "V: MIC ON" : "V: MIC OFF")
                : string.IsNullOrEmpty(_voice.LastError) ? "CLICK ALLOW FOR THE MIC - CONNECTING VOICE" : "VOICE OFF - ALLOW THE MIC, THEN RELOAD";
            if (_status.text != text) _status.text = text;
            _status.color = (live && !_voice.MicBlocked) || (!live && string.IsNullOrEmpty(_voice.LastError)) ? Off : Slash;
        }

        // Small caption under the two buttons.
        private Text StatusLabel()
        {
            var go = new GameObject("Status", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(transform, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(1f, 0f);
            r.anchoredPosition = new Vector2(-Margin, Margin + 12);
            r.sizeDelta = new Vector2(420, 26);
            var t = go.GetComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = 18;
            t.alignment = TextAnchor.LowerRight;
            t.raycastTarget = false;
            return t;
        }

        private static void Paint(Image icon, Image slash, bool on)
        {
            icon.color = on ? On : Off;
            slash.enabled = !on;
        }

        // A square button anchored to the bottom-right corner, x offset from the right edge.
        private (Image icon, Image slash) Button(string name, Sprite art, Sprite slashArt, float x, UnityEngine.Events.UnityAction onClick)
        {
            var frame = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            frame.transform.SetParent(transform, false);
            var r = (RectTransform)frame.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(1f, 0f);
            r.anchoredPosition = new Vector2(x, Margin + 40);
            r.sizeDelta = new Vector2(Size, Size);
            frame.GetComponent<Image>().color = Frame;
            frame.GetComponent<Button>().onClick.AddListener(onClick);
            return (Child(frame.transform, "Icon", art, 44), Child(frame.transform, "Slash", slashArt, 52));
        }

        private static Image Child(Transform parent, string name, Sprite sprite, float size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform;
            r.sizeDelta = new Vector2(size, size);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            if (name == "Slash") image.color = Slash;
            return image;
        }

        private static string[] SlashArt()
        {
            var rows = new string[16];
            for (int y = 0; y < 16; y++)
            {
                var row = new char[16];
                for (int x = 0; x < 16; x++) row[x] = Mathf.Abs(x - y) <= 1 ? '#' : '.';
                rows[y] = new string(row);
            }
            return rows;
        }

        // White pixels where the art has '#'; tinted by the Image colour.
        private static Sprite Draw(string[] art)
        {
            var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                    tex.SetPixel(x, 15 - y, art[y][x] == '#' ? Color.white : Color.clear);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16f);
        }
    }
}
