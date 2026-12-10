using LastDescent.Core;
using LastDescent.Flow;
using LastDescent.Net;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static LastDescent.UI.UiKit;

namespace LastDescent.UI
{
    /// <summary>
    /// The co-op lobby from the kit's Phase 06 ("02 CO-OP LOBBY / HOST", "03 … / GUEST / READY", "04 … / GUEST / CANCEL",
    /// inner frame "Screen / Co-op Lobby") and its "VIEW MAP / 1/2 | 2/2" overlay. Shown to both players of an online
    /// room while <see cref="RunDirector.InCoopLobby"/> is true: room code and player count, the two player cards, the
    /// CHAPTER 1 map cards (only the playable ones can be picked, by the host), VIEW MAP, LEAVE LOBBY, and START GAME
    /// (host, enabled by <see cref="RunDirector.CanStartGame"/>) or READY / CANCEL (guest). Solo with the bot never shows it.
    /// The screen only displays synced state and asks <see cref="RunDirector"/> / <see cref="SessionService"/> to act.
    /// </summary>
    public class CoopLobbyScreen : MonoBehaviour
    {
        private static readonly string[] MapNames = { "THE DESCENT", "MAYA TEMPLE", "FROST RUINS", "ASHEN KEEP" };
        private static readonly string[] MapArt = { "MapTheDescent", "MapMayaTemple", "MapFrostRuins", "MapAshenKeep" };
        // Kit map cards: card x and width, artwork x (from the card) and width.
        private static readonly float[] CardX = { 98, 382, 652, 927 }, CardW = { 262, 248, 252, 254 };
        private static readonly float[] ArtX = { 6, 6, 6, 7 }, ArtW = { 250, 235, 240, 242 };
        // Kit "Title / Pixel underline": dash spans along the 374 px line.
        private static readonly float[] Dashes = { 0, 25, 40, 100, 116, 184, 200, 262, 278, 302, 318, 340, 355, 374 };
        // Kit "Player connection": two chain links (polylines from the vector, 54 × 34).
        private static readonly Vector2[] LinkA = { new(24, 6), new(30, 0), new(47, 0), new(54, 7), new(54, 13), new(46, 21), new(25, 21) };
        private static readonly Vector2[] LinkB = { new(30, 27), new(24, 34), new(7, 34), new(0, 27), new(0, 20), new(8, 12), new(28, 12) };

        private static readonly Color Ink = Hex("#f8f4eb"), Amber = Hex("#f9ad31"), Line = Hex("#a3b7ce"),
            CardFill = Hex("#06131f"), Waiting = Hex("#b80609"), Joined = Hex("#3aa906");

        private static CoopLobbyScreen _instance;

        /// <summary>True while the lobby screen is shown (the in-match waiting panel stays hidden meanwhile).</summary>
        public static bool Visible { get; private set; }

        private SessionService _service;
        private RectTransform _root, _roomCode, _map;
        private TextMeshProUGUI _count, _guestName, _guestTag, _mapStatus, _mapCount;
        private RawImage _guestPortrait;
        private readonly Image[][] _cardStroke = new Image[4][];
        private readonly Button[] _cards = new Button[4];
        private PixelButton _viewMap, _leave, _start, _ready, _cancel, _back;
        private Selectable _focus;
        private string _code;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (_instance) return;
            var go = new GameObject(nameof(CoopLobbyScreen));
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<CoopLobbyScreen>();
        }

        private void Awake()
        {
            EnsureEventSystem(transform);
            Build();
        }

        private void OnDestroy()
        {
            if (_instance == this) { _instance = null; Visible = false; }
        }

        private void Update()
        {
            _service = SessionService.Instance;
            var run = RunDirector.Instance;
            bool show = _service && !IsTestRun() && (_service.State is SessionState.Hosting or SessionState.Client)
                        && run && run.InCoopLobby;
            if (show != Visible)
            {
                Visible = show;
                _root.gameObject.SetActive(show);
                _map.gameObject.SetActive(false);
                _focus = null;
            }
            if (!show) return;

            Refresh(run);
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && _map.gameObject.activeSelf) CloseMap();
        }

        private void LateUpdate() => UpdateNavigation();

        private void Refresh(RunDirector run)
        {
            bool host = _service.State == SessionState.Hosting;
            int players = Mathf.Min(PlayerRegistry.All.Count, 2);
            bool guestIn = players >= 2;

            if (_code != _service.JoinCode) BuildRoomCode(_service.JoinCode);
            _count.text = $"|   {players}/2";

            _guestPortrait.color = guestIn ? Color.white : A(Color.white, 0.25f);
            _guestName.color = guestIn ? Ink : Steel;
            _guestTag.text = run.GuestReady ? "READY" : "GUEST";

            for (int i = 0; i < _cards.Length; i++)
            {
                foreach (var stroke in _cardStroke[i]) stroke.color = i == run.SelectedMap ? Amber : Line;
                _cards[i].interactable = host && i < RunDirector.PlayableMaps;
            }

            _start.gameObject.SetActive(host);
            _start.interactable = run.CanStartGame;
            _ready.gameObject.SetActive(!host && !run.GuestReady);
            _cancel.gameObject.SetActive(!host && run.GuestReady);

            _mapStatus.text = guestIn ? "PLAYER 2 JOINED THE ROOM" : "WAITING FOR PLAYER";
            _mapStatus.color = guestIn ? Joined : Waiting;
            _mapCount.text = $"{players}/2";

            // Keyboard/gamepad entry: the main action (START GAME once it can be pressed, else LEAVE LOBBY; READY/CANCEL).
            Selectable want = host ? (_start.interactable ? _start : _leave) : run.GuestReady ? _cancel : _ready;
            if (want != _focus && !_map.gameObject.activeSelf)
            {
                _focus = want;
                Focus(want);
            }
        }

        private void OpenMap()
        {
            _map.gameObject.SetActive(true);
            Focus(_back);
        }

        private void CloseMap()
        {
            _map.gameObject.SetActive(false);
            Focus(_viewMap);
        }

        private void Leave()
        {
            if (_service) _ = _service.LeaveAsync();
        }

        // ---------------- Layout (kit 1280 × 720, "Screen / Co-op Lobby" coordinates) ----------------

        private void Build()
        {
            AddCanvas(gameObject, 95); // above the in-match screens (90), below the main menu (100)
            _root = Layer(transform, "Co-op Lobby", Hex("#06101b"));
            _root.GetComponent<Image>().raycastTarget = true;
            var f = Frame(_root);
            Art(f, "Background / Dungeon", LoadTexture("Lobby/Background"), 0, 0, 1280, 720);

            Label(f, "Title", "CO-OP LOBBY", 84, 37, 598, 55, 32.5f, Ink, align: TextAlignmentOptions.Left);
            var underline = Group(f, "Title / Pixel underline", 90, 94.5f, 374, 7);
            for (int i = 0; i < Dashes.Length; i += 2)
                Box(underline, "Dash", Dashes[i], 0, Dashes[i + 1] - Dashes[i], 7, Hex("#8ca6be"));

            _roomCode = Group(f, "Room code", 0, 0, 1280, 720);
            BuildRoomCode("");

            PlayerCard(f, "Player 1 / HOST", 96, "Lobby/PortraitHost", "PLAYER 1", "HOST", out _, out _, out _);
            PlayerCard(f, "Player 2 / GUEST", 709, "Lobby/PortraitGuest", "PLAYER 2", "GUEST",
                out _guestPortrait, out _guestName, out _guestTag);
            var link = Group(f, "Player connection", 616, 230, 54, 34);
            Polyline(link, LinkA, 7f, Hex("#9bb1cb"));
            Polyline(link, LinkB, 7f, Hex("#9bb1cb"));

            Label(f, "Chapter", "CHAPTER 1", 94, 361, 176, 41, 18f, Ink, align: TextAlignmentOptions.Left);
            Box(f, "Map section divider", 268, 380, 916, 5, Line);
            for (int i = 0; i < MapNames.Length; i++) MapCard(f, i);

            _viewMap = KitButton(f, "VIEW MAP", PixelButton.Variant.Secondary, 172, 563, 133, 32, OpenMap);
            _leave = KitButton(f, "LEAVE LOBBY", PixelButton.Variant.Secondary, 85, 631, 252, 54, Leave);
            _start = KitButton(f, "START GAME", PixelButton.Variant.Primary, 941, 631, 254, 54,
                () => { if (RunDirector.Instance) RunDirector.Instance.ServerStartGame(); });
            _ready = KitButton(f, "READY", PixelButton.Variant.Primary, 941, 631, 254, 54,
                () => { if (RunDirector.Instance) RunDirector.Instance.RequestGuestReady(true); });
            _cancel = KitButton(f, "CANCEL", PixelButton.Variant.Secondary, 941, 631, 254, 54,
                () => { if (RunDirector.Instance) RunDirector.Instance.RequestGuestReady(false); });

            BuildMap();
            _root.gameObject.SetActive(false);
        }

        // Kit "Room code": ROOM CODE, the code (amber) and "|   n/2" in a pixel frame. The kit is drawn for a 4-letter
        // code; real codes are 6-8, so the box keeps its right edge and grows to the left.
        private void BuildRoomCode(string code)
        {
            _code = code;
            for (int i = _roomCode.childCount - 1; i >= 0; i--)
            {
                var child = _roomCode.GetChild(i);
                child.SetParent(null, false);
                Destroy(child.gameObject);
            }
            float codeW = Mathf.Max(73f, code.Length * 17.17f + 4f);
            float x = 1193f - 69f - codeW - 6f - 115f - 17f; // right edge - count - code - gap - label - padding
            PixelFrame(_roomCode, "Pixel frame", x, 52, 1193f - x, 33.5f, CardFill, Line);
            Label(_roomCode, "ROOM CODE", "ROOM CODE", x + 17f, 50, 115, 37, 12.05f, Ink, align: TextAlignmentOptions.Left);
            var c = Label(_roomCode, "Code", code, x + 138f, 50, codeW, 37, 17.17f, Amber, align: TextAlignmentOptions.Left);
            c.textWrappingMode = TextWrappingModes.NoWrap;
            _count = Label(_roomCode, "Players", "", 1124, 50, 69, 37, 9.3f, Ink, align: TextAlignmentOptions.Left);
            _count.textWrappingMode = TextWrappingModes.NoWrap;
        }

        // Kit "Player n / HOST|GUEST": portrait, divider, PLAYER n and the amber role tag.
        private static void PlayerCard(Transform parent, string name, float x, string portrait, string player, string role,
            out RawImage art, out TextMeshProUGUI nameText, out TextMeshProUGUI tag)
        {
            var card = Group(parent, name, x, 190, 475, 112);
            PixelFrame(card, "Pixel frame", 2, 2, 471, 108.4f, CardFill, Line);
            art = Art(card, "Artwork / " + role, LoadTexture(portrait), 73, 11, 74, 94);
            Box(card, "Divider", 189, 16, 4, 79, Line);
            nameText = Label(card, "Name", player, 224, 15, 238, 35, 27.59f, Ink, align: TextAlignmentOptions.Left);
            var box = Group(card, role, 225, 58, 103, 34);
            PixelFrame(box, "Pixel frame", 2, 2, 98.7f, 30.4f, CardFill, Amber);
            tag = Label(box, "Tag", role, 0, 0, 103, 34, 17.63f, Amber, align: TextAlignmentOptions.Center);
        }

        // Kit "Map / NAME": artwork, name, a lock on maps that can't be played yet; gold frame on the selected map.
        private void MapCard(Transform parent, int i)
        {
            float w = CardW[i];
            var card = Box(parent, "Map / " + MapNames[i], CardX[i], 408, w, 141, Color.clear);
            card.raycastTarget = true;
            _cardStroke[i] = PixelFrame(card.transform, "Pixel frame", 2, 2, w - 4, 137.4f, CardFill, Line);
            Art(card.transform, "Artwork / " + MapNames[i], LoadTexture("Lobby/" + MapArt[i]), ArtX[i], 6, ArtW[i], 102);
            if (i >= RunDirector.PlayableMaps) Lock(card.transform, (w - 53.3f) / 2f, 24);
            Label(card.transform, "Name", MapNames[i], 0, 108, w, 31, 17.63f, Ink, align: TextAlignmentOptions.Center);

            var button = card.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None }; // one playable map: nothing to pick by keys
            int index = i;
            button.onClick.AddListener(() => { if (RunDirector.Instance) RunDirector.Instance.ServerSelectMap(index); });
            _cards[i] = button;
        }

        // Kit "VIEW MAP / 1/2 | 2/2": the dungeon map with the live room status on top.
        private void BuildMap()
        {
            _map = Layer(_root, "View Map", Hex("#060a12"));
            _map.GetComponent<Image>().raycastTarget = true;
            var f = Frame(_map);
            Art(f, "Artwork / Dungeon Map", LoadTexture("Lobby/DungeonMap"), 0, 0, 1280, 720);
            var status = Panel(f, "Room status", 463, 16, 354, 32, Hex("#131a27"), Hex("#faba52"), 1f);
            _mapStatus = Label(status, "Status", "", 10, 0, 238, 32, 9f, Waiting, align: TextAlignmentOptions.Left);
            _mapCount = Label(status, "Players", "", 284, 0, 59, 32, 9f, Hex("#faf5e8"), align: TextAlignmentOptions.Right);
            _back = KitButton(f, "BACK TO LOBBY", PixelButton.Variant.Secondary, 510, 644, 260, 54, CloseMap);
            _map.gameObject.SetActive(false);
        }

        /// <summary>
        /// Kit "Pixel frame": a stepped-corner box (corners stepped 8/4 px across, 3/7 px down) with a centred
        /// <paramref name="t"/> px stroke on the vector outline (x, y, w, h). Returns the stroke parts (to recolour).
        /// </summary>
        private static Image[] PixelFrame(Transform parent, string name, float x, float y, float w, float h,
            Color fill, Color stroke, float t = 2.5f)
        {
            var g = Group(parent, name, x - t / 2f, y - t / 2f, w + t, h + t);
            var edge = Stepped(g, 0, 0, w + t, h + t, stroke);
            Stepped(g, t, t, w - t, h - t, fill);
            return edge;
        }

        private static Image[] Stepped(Transform parent, float x, float y, float w, float h, Color color) => new[]
        {
            Box(parent, "Step", x + 8, y, w - 16, h, color),
            Box(parent, "Step", x + 4, y + 3, w - 8, h - 6, color),
            Box(parent, "Step", x, y + 7, w, h - 14, color),
        };

        // Kit "bxs:lock" (53 × 67), drawn on its 16 × 20 grid: shackle, body with stepped corners, keyhole.
        private static void Lock(Transform parent, float x, float y)
        {
            const float u = 10f / 3f;
            var g = Group(parent, "bxs:lock", x, y, 16 * u, 20 * u);
            Box(g, "Shackle top", 5 * u, 0, 6 * u, 2 * u, Line);
            Box(g, "Shackle left", 3 * u, 2 * u, 2 * u, 6 * u, Line);
            Box(g, "Shackle right", 11 * u, 2 * u, 2 * u, 6 * u, Line);
            Box(g, "Body", 0, 9 * u, 16 * u, 10 * u, Line);
            Box(g, "Body top", 1 * u, 8 * u, 14 * u, 12 * u, Line);
            Box(g, "Keyhole", 7 * u, 12 * u, 2 * u, 6 * u, CardFill);
        }

        // Straight segments of thickness t (kit px) through the points, with square ends so the corners close.
        private static void Polyline(Transform parent, Vector2[] points, float t, Color color)
        {
            for (int i = 0; i + 1 < points.Length; i++)
            {
                Vector2 a = points[i], b = points[i + 1], d = b - a;
                var bar = Box(parent, "Segment", 0, 0, d.magnitude + t, t, color).rectTransform;
                bar.pivot = new Vector2(0.5f, 0.5f);
                bar.anchoredPosition = new Vector2((a.x + b.x) * 0.5f * S, -(a.y + b.y) * 0.5f * S);
                bar.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            }
        }
    }
}
