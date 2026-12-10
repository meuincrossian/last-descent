using System;
using System.Threading.Tasks;
using LastDescent.DebugTools;
using LastDescent.Net;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static LastDescent.UI.UiKit;

namespace LastDescent.UI
{
    /// <summary>
    /// Start screen, kit Phase 06 "Screen / main": LAST DESCENT title, PLAY CO-OP · HOW TO PLAY · SETTINGS · QUIT GAME,
    /// dungeon-gate artwork on the right. PLAY CO-OP opens a kit dialog (create a room, join with a code, play with
    /// the bot); HOW TO PLAY opens <see cref="GuideScreen"/>, SETTINGS <see cref="SettingsScreen"/>, QUIT GAME the
    /// kit "Screen / quit" confirmation. Replaces the IMGUI start screen of <see cref="RoomMenu"/>.
    /// Shown while the session is offline/connecting; builds its own canvas and survives scene reloads.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        private static MainMenu _instance;

        private SessionService _service;
        private Canvas _canvas;
        private RectTransform _home, _play, _join, _quit, _guide;
        private SettingsScreen _settings;
        private PixelButton _playOpen, _create, _joinOpen, _bot, _joinGo, _cancelQuit, _guideBack;
        private PixelButton _pending; // the button that started the current create/join/bot attempt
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
            EnsureEventSystem(transform);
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
                if (show) Show(null);
            }
            if (!show) return;

            bool offline = _service.State == SessionState.Offline && !_busy;
            foreach (var b in new[] { _create, _joinOpen, _bot, _joinGo })
            {
                b.interactable = offline;
                b.Busy = !offline && b == _pending; // only the button used shows Busy; the others are just disabled
            }
            _status.text = _service.State switch
            {
                SessionState.Initializing => "SIGNING IN...",
                SessionState.Connecting => "CONNECTING TO ROOM...",
                _ => _error,
            };
            _status.color = _error.Length > 0 && _service.State == SessionState.Offline ? Danger : Mist;

            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (_quit.gameObject.activeSelf || _play.gameObject.activeSelf || _guide.gameObject.activeSelf
                    || _settings.Root.gameObject.activeSelf) Show(null);
                else if (_join.gameObject.activeSelf) Show(_play);
            }
        }

        private void LateUpdate() => UpdateNavigation();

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
            _pending = _joinGo;
            Run(_service.JoinByCodeAsync(code));
        }

        /// <summary>Show one overlay (null = just the home screen) and focus its first control.</summary>
        private void Show(RectTransform overlay)
        {
            _play.gameObject.SetActive(overlay == _play);
            _join.gameObject.SetActive(overlay == _join);
            _quit.gameObject.SetActive(overlay == _quit);
            _guide.gameObject.SetActive(overlay == _guide);
            if (overlay == _settings.Root) _settings.Open(); else _settings.Root.gameObject.SetActive(false);
            Selectable first = overlay == null ? _playOpen : overlay == _play ? _create : overlay == _join ? (Selectable)_code
                : overlay == _quit ? _cancelQuit : overlay == _guide ? _guideBack : null;
            if (first) Focus(first);
            if (overlay == _join) _code.ActivateInputField();
        }

        // ---------------- Layout (kit 1280 × 720, see UiKit) ----------------

        private void Build()
        {
            _canvas = AddCanvas(gameObject, 100); // above the HUD (10) and the in-match screens (90)
            var root = Layer(transform, "Main", ScreenBg);

            // Artwork: 812 × 720 on the right edge (FILL), with a narrow vignette on its left edge.
            var art = (RectTransform)Art(root, "Dungeon gate", LoadTexture("Background"), 0, 0, 812, 720).transform.parent;
            art.anchorMin = new Vector2(1f, 0f); art.anchorMax = Vector2.one; art.pivot = new Vector2(1f, 0.5f);
            art.anchoredPosition = Vector2.zero; art.sizeDelta = new Vector2(812f * S, 0f);
            var edge = Shade(art, "Vignette", 0, 0, 68, 720, Direction.LeftToRight,
                A(ScreenBg, 0.9f), A(ScreenBg, 0.23f), A(ScreenBg, 0f)).rectTransform;
            edge.anchorMin = Vector2.zero; edge.anchorMax = new Vector2(0f, 1f); edge.sizeDelta = new Vector2(68f * S, 0f);

            // Left column, pinned to the left edge.
            _home = Frame(root, "Home");
            _home.anchorMin = _home.anchorMax = _home.pivot = new Vector2(0f, 0.5f);
            var title = Label(_home, "Title", "LAST\nDESCENT", 63, 77, 555, 132, 48, Title);
            title.lineSpacing = 37.5f; // kit: 66 px lines for 48 px type
            _playOpen = KitButton(_home, "PLAY CO-OP", PixelButton.Variant.Primary, 64, 278, 325, 78, () => { _error = ""; Show(_play); });
            KitButton(_home, "HOW TO PLAY", PixelButton.Variant.Secondary, 64, 364, 325, 78, () => Show(_guide));
            KitButton(_home, "SETTINGS", PixelButton.Variant.Secondary, 64, 450, 325, 78, () => Show(_settings.Root));
            var quit = KitButton(_home, "QUIT GAME", PixelButton.Variant.Secondary, 64, 536, 325, 78, () => Show(_quit));
#if UNITY_WEBGL
            quit.gameObject.SetActive(false); // a browser tab can't quit
#endif
            Label(_home, "Credits", "CREDITS", 64, 658, 320, 18, 13, Paper);

            BuildPlay(root);
            BuildJoin(root);
            BuildQuit(root);
            _guide = GuideScreen.Build(root, () => Show(null), out _guideBack);
            _settings = new SettingsScreen(root, () => Show(null));

            // Status line stays on top of every overlay.
            var top = Frame(root, "Status");
            top.anchorMin = top.anchorMax = top.pivot = new Vector2(0f, 0.5f);
            _status = Label(top, "Status", "", 64, 690, 1150, 18, 10, Mist);
            Show(null);
        }

        private RectTransform Overlay(Transform root, string name)
        {
            var layer = Layer(root, name, Hex("#04060b85")); // kit "Dim menu" #04060b @ 52 %
            layer.GetComponent<Image>().raycastTarget = true;
            return layer;
        }

        // PLAY CO-OP: create a room (share the code), join with a code, or play with the bot.
        private void BuildPlay(Transform root)
        {
            _play = Overlay(root, "Play Co-op");
            var d = Dialog(Frame(_play), "Dialog", 388, 244, 233, Hex("#677992"), "PLAY CO-OP", Title,
                "Create a room or join a friend.", out _, out _);
            _create = KitButton(d, "CREATE ROOM", PixelButton.Variant.Primary, 22, 87, 224, 54, () => { _pending = _create; Run(_service.CreateSessionAsync()); });
            _joinOpen = KitButton(d, "JOIN ROOM", PixelButton.Variant.Secondary, 262, 87, 224, 54, () => { _error = ""; Show(_join); });
            _bot = KitButton(d, "PLAY WITH BOT", PixelButton.Variant.Secondary, 22, 157, 224, 54, () => { _error = ""; _pending = _bot; _service.StartSoloWithBot(); });
            KitButton(d, "BACK", PixelButton.Variant.Secondary, 262, 157, 224, 54, () => Show(null));
        }

        private void BuildJoin(Transform root)
        {
            _join = Overlay(root, "Join Room");
            var d = Dialog(Frame(_join), "Dialog", 388, 244, 233, Hex("#677992"), "JOIN ROOM", Title,
                "Enter the room code from your friend.", out _, out _);
            _code = CodeField(d);
            _joinGo = KitButton(d, "JOIN", PixelButton.Variant.Primary, 22, 157, 224, 54, Join);
            KitButton(d, "BACK", PixelButton.Variant.Secondary, 262, 157, 224, 54, () => Show(_play));
            _code.onSubmit.AddListener(_ => Join());
        }

        // Kit "Screen / quit": dimmed menu behind a two-line pixel frame.
        private void BuildQuit(Transform root)
        {
            _quit = Overlay(root, "Quit");
            var f = Frame(_quit);
            var d = Panel(f, "QUIT GAME?", 428, 222, 424, 277, Hex("#0d141ff7"), Hex("#687a93"));
            Rim(d, "Inner frame", 10, 10, 404, 257, Hex("#293d56"));
            Label(d, "Title", "QUIT GAME?", 28, 51, 357, 34, 23, Title);
            Label(d, "Body", "Close Last Descent and return to the desktop?", 28, 100, 365, 50, 18, Hex("#b5c2d6"), false);
            Label(d, "Esc", "ESC", 345, 25, 52, 15, 11, Hex("#b5c2d6"), align: TextAlignmentOptions.TopRight);
            _cancelQuit = KitButton(d, "CANCEL", PixelButton.Variant.Primary, 28, 191, 172, 42, () => Show(null));
            KitButton(d, "QUIT GAME", PixelButton.Variant.Secondary, 224, 191, 172, 42, Application.Quit);
        }

        // Room code field in the kit's select-field style: framed box, gold uppercase characters.
        private static TMP_InputField CodeField(Transform parent)
        {
            var box = Panel(parent, "Code field", 22, 87, 464, 54, Hex("#1a2636"), Hex("#384a63"));
            var face = box.GetChild(0).GetComponent<Image>();
            var viewport = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            viewport.SetParent(face.transform, false);
            viewport.anchorMin = Vector2.zero; viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(12f, 6f); viewport.offsetMax = new Vector2(-12f, -6f);
            var text = Label(viewport, "Text", "", 0, 0, 0, 0, 20, Gold, align: TextAlignmentOptions.Center);
            var placeholder = Label(viewport, "Placeholder", "CODE", 0, 0, 0, 0, 20, Stone, align: TextAlignmentOptions.Center);
            foreach (var t in new[] { text, placeholder })
            {
                t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
                t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
                t.textWrappingMode = TextWrappingModes.NoWrap;
            }
            var field = box.gameObject.AddComponent<TMP_InputField>();
            face.raycastTarget = true;
            field.targetGraphic = face;
            field.textViewport = viewport;
            field.textComponent = text;
            field.placeholder = placeholder;
            field.characterLimit = 12;
            field.characterValidation = TMP_InputField.CharacterValidation.Alphanumeric;
            field.onValidateInput = (_, _, c) => char.ToUpperInvariant(c);
            field.caretColor = Gold;
            field.customCaretColor = true;
            field.selectionColor = A(Gold, 0.3f);
            if (PixelFont) field.fontAsset = PixelFont;
            return field;
        }
    }
}
