using System;
using System.Threading.Tasks;
using LastDescent.DebugTools;
using LastDescent.Net;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace LastDescent.UI
{
    /// <summary>
    /// Start screen in the Last Descent UI kit style (Figma "LD / UI Kit / Phase 01": colours, pixel buttons,
    /// dungeon-hall background, panel surfaces). Replaces the IMGUI start screen of <see cref="RoomMenu"/>, which keeps
    /// the in-game parts (room code banner while waiting, Esc room panel) and the command-line automation.
    /// Home: PLAY CO-OP (create a room), JOIN ROOM (enter a code), PLAY WITH BOT, CONTROLS, QUIT.
    /// Shown while the session is offline/connecting; builds its own canvas and survives scene reloads.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        // UI kit colour variables (Last Descent / PC beta).
        private static readonly Color Void = Hex("#0b111a"), Panel = Hex("#131c2b"), Stone = Hex("#26384b"),
            Steel = Hex("#718197"), Mist = Hex("#b4c2c7"), Cream = Hex("#f1e7cd"), Gold = Hex("#eeb640"),
            GoldLo = Hex("#916120"), Danger = Hex("#c87872"), Attacker = Hex("#ff3131"), Defender = Hex("#5ce1e6");

        private const string Common = "WASD  MOVE\nMOUSE / SPACE  ATTACK\nE  TAKE / OPEN / TALK\nH  DRINK POTION\nG  GIVE 20 GOLD";
        private const string AttackerKeys = "SHIFT  DASH\n1 2 3  PICK WEAPON\nR  NEXT WEAPON\nF  GRENADE\nE AT TRADER  UPGRADE WEAPON";
        private const string DefenderKeys = "SHIFT  ARMOR\n2 3 4  PICK TRAP\nL-MOUSE  PLACE TRAP\nR-MOUSE  CANCEL\nE AT TRAP  UPGRADE\nT  SEND SUPPLY";

        private static MainMenu _instance;

        private SessionService _service;
        private TMP_FontAsset _font;
        private Canvas _canvas;
        private RectTransform _home, _join, _controls;
        private PixelButton _play, _joinOpen, _bot, _controlsOpen, _quit, _joinGo, _joinBack, _controlsBack;
        private TMP_InputField _code;
        private TextMeshProUGUI _status;
        private string _error = "";
        private bool _busy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (_instance) return;
            var go = new GameObject(nameof(MainMenu));
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<MainMenu>();
        }

        private void Awake()
        {
            var ttf = Resources.Load<Font>("MainMenu/MenuFont");
            if (ttf) _font = TMP_FontAsset.CreateFontAsset(ttf);
            EnsureEventSystem();
            Build();
            // Only once the menu is built: if Build throws, RoomMenu's IMGUI start screen stays as a fallback.
            RoomMenu.StartMenuReplaced = true;
        }

        private void OnDestroy()
        {
            Bind(null);
            if (_instance == this) { _instance = null; RoomMenu.StartMenuReplaced = false; }
        }

        private void Update()
        {
            Bind(SessionService.Instance);
            bool show = _service && !IsTestRun() && _service.State is SessionState.Offline or SessionState.Initializing or SessionState.Connecting;
            if (_canvas.enabled != show)
            {
                _canvas.enabled = show;
                if (show) ShowScreen(_home);
            }
            if (!show) return;

            bool offline = _service.State == SessionState.Offline && !_busy;
            foreach (var b in new[] { _play, _joinOpen, _bot, _joinGo })
            {
                b.interactable = offline;
                b.Busy = !offline;
            }
            _status.text = _service.State switch
            {
                SessionState.Initializing => "SIGNING IN...",
                SessionState.Connecting => "CONNECTING TO ROOM...",
                _ => _error,
            };
            _status.color = _error.Length > 0 && _service.State == SessionState.Offline ? Danger : Mist;

            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && !_home.gameObject.activeSelf) ShowScreen(_home);
        }

        // SessionService lives in the scene and is recreated on every reload.
        private void Bind(SessionService service)
        {
            if (service == _service) return;
            if (_service) _service.Error -= OnError;
            _service = service;
            if (_service) _service.Error += OnError;
        }

        private void OnError(string message) => _error = (message ?? "").ToUpperInvariant();

        private async void Run(Task task)
        {
            _error = "";
            _busy = true;
            try { await task; }
            catch (Exception e) { _error = e.Message.ToUpperInvariant(); }
            finally { _busy = false; }
        }

        private void Join()
        {
            string code = (_code.text ?? "").Trim().ToUpperInvariant();
            if (code.Length == 0) { _error = "ENTER A ROOM CODE"; return; }
            Run(_service.JoinByCodeAsync(code));
        }

        private void ShowScreen(RectTransform screen)
        {
            _home.gameObject.SetActive(screen == _home);
            _join.gameObject.SetActive(screen == _join);
            _controls.gameObject.SetActive(screen == _controls);
            var first = screen == _home ? _play : screen == _join ? (Selectable)_code : _controlsBack;
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(first.gameObject);
            if (screen == _join) _code.ActivateInputField();
        }

        private static bool IsTestRun() => GameObject.Find("Code-based tests runner") != null;

        private void EnsureEventSystem()
        {
            if (EventSystem.current || FindAnyObjectByType<EventSystem>()) return;
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            es.transform.SetParent(transform, false);
        }

        // ---------------- Layout (reference 1920x1080) ----------------

        private void Build()
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 100; // above the HUD (10)
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            // Background: the kit's dungeon hall, filling the screen; a void wash keeps text readable.
            var bg = new GameObject("Background", typeof(RectTransform)).AddComponent<RawImage>();
            bg.transform.SetParent(transform, false);
            var tex = Resources.Load<Texture2D>("MainMenu/Background");
            if (tex) { tex.filterMode = FilterMode.Point; bg.texture = tex; }
            else bg.color = Void;
            bg.raycastTarget = false;
            var fit = bg.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = tex ? (float)tex.width / tex.height : 16f / 9f;
            Stretch(Img(transform, "Wash", new Color(Void.r, Void.g, Void.b, 0.35f)).rectTransform);
            var left = Img(transform, "Left shade", new Color(Void.r, Void.g, Void.b, 0.55f)).rectTransform;
            left.anchorMin = Vector2.zero; left.anchorMax = new Vector2(0.42f, 1f); left.offsetMin = left.offsetMax = Vector2.zero;

            // Title block (top left, like the kit's CO-OP LOBBY header).
            var title = Label(transform, "Title", "LAST DESCENT", 76, Cream, TextAlignmentOptions.Left);
            Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(120f, -150f), new Vector2(1100f, 100f));
            AddShadow(title);
            var rule = Img(transform, "Title rule", GoldLo).rectTransform;
            Place(rule, new Vector2(0f, 1f), new Vector2(120f, -214f), new Vector2(760f, 6f));
            var ruleHi = Img(rule, "Highlight", Gold).rectTransform;
            ruleHi.anchorMin = new Vector2(0f, 0.5f); ruleHi.anchorMax = new Vector2(1f, 1f); ruleHi.offsetMin = ruleHi.offsetMax = Vector2.zero;
            var sub = Label(transform, "Subtitle", "A TWO-PLAYER DUNGEON RAID", 20, Mist, TextAlignmentOptions.Left);
            Place(sub.rectTransform, new Vector2(0f, 1f), new Vector2(120f, -250f), new Vector2(1000f, 40f));

            _status = Label(transform, "Status", "", 18, Mist, TextAlignmentOptions.Left);
            Place(_status.rectTransform, new Vector2(0f, 0f), new Vector2(120f, 70f), new Vector2(1300f, 40f));
            var hint = Label(transform, "Hint", "ENTER  SELECT     ESC  BACK", 14, Steel, TextAlignmentOptions.Right);
            Place(hint.rectTransform, new Vector2(1f, 0f), new Vector2(-80f, 70f), new Vector2(700f, 30f), new Vector2(1f, 0.5f));

            BuildHome();
            BuildJoin();
            BuildControls();
            ShowScreen(_home);
        }

        private void BuildHome()
        {
            _home = Box(transform, "Home", new Vector2(0f, 1f), new Vector2(120f, -320f), new Vector2(520f, 600f), new Vector2(0f, 1f));
            var size = new Vector2(480f, 84f);
            _play = MakeButton(_home, "PLAY CO-OP", PixelButton.Variant.Primary, size, 0);
            _joinOpen = MakeButton(_home, "JOIN ROOM", PixelButton.Variant.Secondary, size, 1);
            _bot = MakeButton(_home, "PLAY WITH BOT", PixelButton.Variant.Secondary, size, 2);
            _controlsOpen = MakeButton(_home, "CONTROLS", PixelButton.Variant.Secondary, size, 3);
            _quit = MakeButton(_home, "QUIT", PixelButton.Variant.Secondary, size, 4);
#if UNITY_WEBGL
            _quit.gameObject.SetActive(false); // a browser tab can't quit
#endif
            _play.onClick.AddListener(() => Run(_service.CreateSessionAsync()));
            _joinOpen.onClick.AddListener(() => { _error = ""; ShowScreen(_join); });
            _bot.onClick.AddListener(() => { _error = ""; _service.StartSoloWithBot(); });
            _controlsOpen.onClick.AddListener(() => ShowScreen(_controls));
            _quit.onClick.AddListener(Application.Quit);
        }

        private void BuildJoin()
        {
            _join = SurfacePanel("Join", new Vector2(660f, 400f));
            var head = Label(_join, "Heading", "JOIN ROOM", 34, Cream, TextAlignmentOptions.Center);
            Place(head.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(600f, 50f));
            var help = Label(_join, "Help", "ENTER THE ROOM CODE FROM YOUR FRIEND", 14, Mist, TextAlignmentOptions.Center);
            Place(help.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(600f, 30f));
            _code = CodeField(_join);
            _joinBack = PixelButton.Create(_join, "BACK", "BACK", PixelButton.Variant.Secondary, _font, new Vector2(260f, 76f), 22f);
            Place((RectTransform)_joinBack.transform, new Vector2(0.5f, 0f), new Vector2(-145f, 70f), new Vector2(260f, 76f));
            _joinGo = PixelButton.Create(_join, "JOIN", "JOIN", PixelButton.Variant.Primary, _font, new Vector2(260f, 76f), 22f);
            Place((RectTransform)_joinGo.transform, new Vector2(0.5f, 0f), new Vector2(145f, 70f), new Vector2(260f, 76f));
            _joinBack.onClick.AddListener(() => ShowScreen(_home));
            _joinGo.onClick.AddListener(Join);
            _code.onSubmit.AddListener(_ => Join());
        }

        private void BuildControls()
        {
            _controls = SurfacePanel("Controls", new Vector2(1240f, 620f));
            var head = Label(_controls, "Heading", "CONTROLS", 34, Cream, TextAlignmentOptions.Center);
            Place(head.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(1000f, 50f));
            Column(_controls, "BOTH", Cream, Common, -400f);
            Column(_controls, "ATTACKER", Attacker, AttackerKeys, 0f);
            Column(_controls, "DEFENDER", Defender, DefenderKeys, 400f);
            var rule = Label(_controls, "Rule", "ONE PLAYER FALLS = BOTH LOSE.  RUN THROUGH THE GATE FIRST TO BE THE ATTACKER.", 12, Mist, TextAlignmentOptions.Center);
            Place(rule.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1160f, 30f));
            _controlsBack = PixelButton.Create(_controls, "BACK", "BACK", PixelButton.Variant.Secondary, _font, new Vector2(300f, 76f), 22f);
            Place((RectTransform)_controlsBack.transform, new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(300f, 76f));
            _controlsBack.onClick.AddListener(() => ShowScreen(_home));
        }

        private void Column(Transform parent, string title, Color color, string body, float x)
        {
            var t = Label(parent, title, title, 22, color, TextAlignmentOptions.Left);
            Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(x, -140f), new Vector2(360f, 36f));
            var b = Label(parent, title + " keys", body, 13, Cream, TextAlignmentOptions.TopLeft);
            b.lineSpacing = 40f;
            Place(b.rectTransform, new Vector2(0.5f, 1f), new Vector2(x, -290f), new Vector2(360f, 240f));
        }

        // Kit panel (C02): steel edge, dark surface, centred.
        private RectTransform SurfacePanel(string name, Vector2 size)
        {
            var edge = Img(transform, name, Steel).rectTransform;
            Place(edge, new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), size);
            var face = Img(edge, "Surface", Panel).rectTransform;
            face.anchorMin = Vector2.zero; face.anchorMax = Vector2.one; face.offsetMin = new Vector2(4f, 4f); face.offsetMax = new Vector2(-4f, -4f);
            var inset = Img(face, "Inset line", Stone).rectTransform;
            inset.anchorMin = new Vector2(0f, 1f); inset.anchorMax = Vector2.one; inset.offsetMin = new Vector2(0f, -3f); inset.offsetMax = Vector2.zero;
            return edge;
        }

        // Kit room code field (C10): framed box, big gold characters, uppercase.
        private TMP_InputField CodeField(Transform parent)
        {
            var edge = Img(parent, "Code field", Steel).rectTransform;
            Place(edge, new Vector2(0.5f, 1f), new Vector2(0f, -200f), new Vector2(520f, 96f));
            var face = Img(edge, "Face", Void);
            Stretch(face.rectTransform, 4f);
            var viewport = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            viewport.SetParent(face.transform, false);
            Stretch(viewport, 12f);
            var text = Label(viewport, "Text", "", 40, Gold, TextAlignmentOptions.Center);
            Stretch(text.rectTransform);
            var placeholder = Label(viewport, "Placeholder", "CODE", 40, Stone, TextAlignmentOptions.Center);
            Stretch(placeholder.rectTransform);
            var field = edge.gameObject.AddComponent<TMP_InputField>();
            field.targetGraphic = face;
            field.textViewport = viewport;
            field.textComponent = text;
            field.placeholder = placeholder;
            field.characterLimit = 12;
            field.characterValidation = TMP_InputField.CharacterValidation.Alphanumeric;
            field.onValidateInput = (_, _, c) => char.ToUpperInvariant(c);
            field.caretColor = Gold;
            field.customCaretColor = true;
            field.selectionColor = new Color(Gold.r, Gold.g, Gold.b, 0.3f);
            if (_font) field.fontAsset = _font;
            return field;
        }

        private PixelButton MakeButton(Transform parent, string text, PixelButton.Variant variant, Vector2 size, int row)
        {
            var b = PixelButton.Create(parent, text, text, variant, _font, size, 24f);
            Place((RectTransform)b.transform, new Vector2(0f, 1f), new Vector2(0f, -row * (size.y + 22f)), size, new Vector2(0f, 1f));
            return b;
        }

        private TextMeshProUGUI Label(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align)
        {
            var t = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            t.transform.SetParent(parent, false);
            if (_font) t.font = _font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            return t;
        }

        // Hard pixel drop shadow: a dark copy of the text, offset down-right, drawn behind it.
        private static void AddShadow(TextMeshProUGUI text)
        {
            var copy = Instantiate(text, text.transform.parent);
            copy.name = text.name + " shadow";
            copy.color = new Color(0f, 0f, 0f, 0.85f);
            copy.rectTransform.anchoredPosition = text.rectTransform.anchoredPosition + new Vector2(6f, -6f);
            copy.transform.SetSiblingIndex(text.transform.GetSiblingIndex());
        }

        private static Image Img(Transform parent, string name, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static RectTransform Box(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Vector2 pivot)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            Place(r, anchor, position, size, pivot);
            return r;
        }

        private static void Place(RectTransform r, Vector2 anchor, Vector2 position, Vector2 size, Vector2? pivot = null)
        {
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = pivot ?? (anchor.x == 0f ? new Vector2(0f, 0.5f) : new Vector2(0.5f, 0.5f));
            r.anchoredPosition = position;
            r.sizeDelta = size;
        }

        private static void Stretch(RectTransform r, float inset = 0f)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(inset, inset); r.offsetMax = new Vector2(-inset, -inset);
        }

        private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
    }
}
