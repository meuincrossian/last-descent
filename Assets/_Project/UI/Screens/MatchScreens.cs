using System;
using System.Collections.Generic;
using LastDescent.Core;
using LastDescent.DebugTools;
using LastDescent.Flow;
using LastDescent.Maya;
using LastDescent.Net;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static LastDescent.UI.UiKit;

namespace LastDescent.UI
{
    /// <summary>
    /// In-match screens from the kit's Phase 06, shown while in a room (hosting, client or solo):
    /// <list type="bullet">
    /// <item>Esc: "Screen / pause" (CONTINUE · LEAVE ROOM) and "Screen / leave" (STAY · LEAVE ROOM).</item>
    /// <item>Host with fewer than 2 players: a non-blocking "waiting for player" / "teammate disconnected" panel
    /// (kit "Match Menu / Phase 2" dialog, Connection Error style) with the room code, COPY CODE and LEAVE ROOM.
    /// When the teammate drops mid-run the run is paused (<see cref="PlayerSpawner.WaitingForPartner"/>) and the panel
    /// shows the reconnect countdown. It hides as soon as the teammate (re)joins.</item>
    /// <item><see cref="GameEvents.ShardCollected"/>: "Screen / shard_ember|arcane|crimson|abyss".</item>
    /// <item><see cref="GameEvents.RunEnded"/> (victory): "Screen / gather" → "seal" → "gate" → "victory" → chapter 1
    /// progress (<see cref="ChapterProgressScreen"/>; the clear is saved locally in <see cref="ChapterProgress"/>);
    /// (defeat): "Screen / defeat" (also when <see cref="PlayerSpawner.PartnerLost"/> ends the run after the countdown).
    /// In the MAYA TEMPLE map (<see cref="MayaTemple"/>) a victory shows "victory" with the temple's lines, then the progress
    /// (MAYA TEMPLE saved as cleared).</item>
    /// </list>
    /// Event screens queue and advance with their button. The screens only display state and call
    /// <see cref="SessionService.LeaveAsync"/>; they never change the run. Replaces <see cref="RoomMenu"/>'s IMGUI
    /// waiting banner and pause panel.
    /// </summary>
    public class MatchScreens : MonoBehaviour
    {
        private static readonly string[] ShardNames = { "EMBER", "ARCANE", "CRIMSON", "ABYSS" };
        private static readonly string[] ShardNumerals = { "I", "II", "III", "IV" };
        private static readonly string[] ShardMoments = { "EASY ROOM CLEARED", "CORRIDOR DEFENDED", "HARD ROOM CLEARED", "GUARDIAN DEFEATED" };
        private static readonly Color[] ShardColors = { Hex("#ffa645"), Hex("#5ee8ff"), Hex("#ff6e57"), Hex("#c77aff") };
        // Kit fragment icons (blade, shield, ember, eye): widths, and x positions in the shard progress box.
        private static readonly float[] FragmentWidths = { 22, 32, 23, 31 };

        private static MatchScreens _instance;

        private readonly Queue<Action> _queue = new();
        // Shard popups close by themselves (playtest 4): the run keeps going under them and a missed CONTINUE
        // left players fighting behind a dark wash.
        private const float ShardPopupSeconds = 4f;
        private GameObject _autoCloseRoot;
        private float _autoCloseAt;
        private SessionService _service;
        private Canvas _canvas;
        private RectTransform _root, _event, _waiting, _pause, _leave;
        private TextMeshProUGUI _waitTitle, _waitBody;
        private Image _waitStroke;
        private PixelButton _continue, _stay;
        private Selectable _eventFocus;
        private int _mask;
        private bool _ended, _partnerLost, _hadPartner;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (_instance) return;
            var go = new GameObject(nameof(MatchScreens));
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<MatchScreens>();
        }

        private void Awake()
        {
            EnsureEventSystem(transform);
            Build();
            RoomMenu.RoomScreensReplaced = true;
        }

        private void OnEnable()
        {
            Subscribe();
            SceneManager.sceneLoaded += OnSceneLoaded;
            PlayerSpawner.PartnerLost += OnPartnerLost;
        }

        private void OnDisable()
        {
            Unsubscribe();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            PlayerSpawner.PartnerLost -= OnPartnerLost;
        }

        private void OnDestroy()
        {
            if (_instance == this) { _instance = null; RoomMenu.RoomScreensReplaced = false; }
        }

        // GameEvents.ClearAll() may run on scene unload; resubscribe after every load. A reload also restarts the run.
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Unsubscribe();
            Subscribe();
            ResetRun();
        }

        private void Subscribe()
        {
            GameEvents.ShardCollected += OnShard;
            GameEvents.RunEnded += OnRunEnded;
        }

        private void Unsubscribe()
        {
            GameEvents.ShardCollected -= OnShard;
            GameEvents.RunEnded -= OnRunEnded;
        }

        private void ResetRun()
        {
            _queue.Clear();
            ClearEvent();
            _mask = 0;
            _ended = _partnerLost = false;
        }

        private void Update()
        {
            _service = SessionService.Instance;
            bool inRoom = _service && !IsTestRun() && _service.State is SessionState.Hosting or SessionState.Client or SessionState.Solo;
            if (!inRoom)
            {
                if (_canvas.enabled) { _canvas.enabled = false; ResetRun(); Close(); }
                _hadPartner = false;
                return;
            }
            _canvas.enabled = true;
            if (_autoCloseRoot && Time.unscaledTime >= _autoCloseAt) { _autoCloseRoot = null; Next(); }
            // Waiting for / lost the teammate (host only; a client that loses the host is sent back to the menu).
            int players = PlayerRegistry.All.Count;
            if (players >= 2) _hadPartner = true;
            bool waiting = _service.State == SessionState.Hosting && players < 2 && !_ended && !CoopLobbyScreen.Visible; // the lobby shows n/2 itself
            if (_waiting.gameObject.activeSelf != waiting) _waiting.gameObject.SetActive(waiting);
            if (waiting)
            {
                _waitTitle.text = _hadPartner ? "TEAMMATE DISCONNECTED" : "WAITING FOR PLAYER";
                _waitTitle.color = _waitStroke.color = _hadPartner ? Hex("#ff3131") : Title;
                int left = PlayerSpawner.ReconnectSecondsLeft;
                _waitBody.text = PlayerSpawner.WaitingForPartner
                    ? $"WAITING TO RECONNECT  <color=#ffbd59>{left / 60}:{left % 60:00}</color>  ·  CODE <color=#ffbd59>{_service.JoinCode}</color>"
                    : _hadPartner ? $"REJOIN CODE  <color=#ffbd59>{_service.JoinCode}</color>"
                    : $"ROOM CODE  <color=#ffbd59>{_service.JoinCode}</color>  (1/2)";
            }

            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && !CoopLobbyScreen.Visible) // no pause over the co-op lobby
            {
                if (_leave.gameObject.activeSelf) OpenPause();
                else if (_pause.gameObject.activeSelf) Close();
                else OpenPause();
            }
        }

        private void LateUpdate() => UpdateNavigation();

        private void OpenPause()
        {
            _leave.gameObject.SetActive(false);
            _pause.gameObject.SetActive(true);
            Focus(_continue);
        }

        private void OpenLeave()
        {
            _pause.gameObject.SetActive(false);
            _leave.gameObject.SetActive(true);
            Focus(_stay);
        }

        private void Close()
        {
            _pause.gameObject.SetActive(false);
            _leave.gameObject.SetActive(false);
            if (_eventFocus) Focus(_eventFocus);
        }

        private void Leave()
        {
            Close();
            if (_service) _ = _service.LeaveAsync();
        }

        // ---------------- Game events ----------------

        private void OnShard(int index, int total)
        {
            if (index < 0 || index >= ShardNames.Length) return;
            _mask |= 1 << index;
            int count = Count(_mask);
            Enqueue(() => ShowShard(index, count));
        }

        private void OnRunEnded(bool victory)
        {
            if (_ended) return;
            _ended = true;
            if (!victory)
            {
                _queue.Clear();
                ShowDefeat();
                return;
            }
            if (MayaTemple.IsActive)
            {
                ChapterProgress.MarkCleared(MayaTemple.MapIndex);
                Enqueue(() => ShowVictory("TEMPLE ESCAPED", "Both explorers escaped the temple.", "MAYA TEMPLE CLEARED", false));
                Enqueue(ShowProgress);
                return;
            }
            ChapterProgress.MarkCleared(0); // THE DESCENT
            Enqueue(() => ShowStory("Gather", "4 / 4  FRAGMENTS", "THE FOUR SHARDS CONVERGE",
                "The four fragments rise from the shared collection and meet in the Boss Room.", "CONTINUE", true));
            Enqueue(() => ShowStory("Seal", "THE ANCIENT SEAL", "THE SEAL IS RESTORED",
                "Four fragments unite and unlock the ancient pedestal.", "CONTINUE", false));
            Enqueue(() => ShowStory("Victory", "CHAPTER COMPLETE", "THE NEXT GATE AWAITS",
                "The ancient seal reveals a route into unexplored lands.", "VIEW RESULTS", false));
            Enqueue(ShowVictory);
            Enqueue(ShowProgress);
        }

        private void OnPartnerLost() => _partnerLost = true; // raised on the host just before RunEnded(false)

        private void Enqueue(Action show)
        {
            _queue.Enqueue(show);
            if (_event.childCount == 0) Next();
        }

        private void Next()
        {
            ClearEvent();
            if (_queue.Count > 0) _queue.Dequeue()();
        }

        private void ClearEvent()
        {
            for (int i = _event.childCount - 1; i >= 0; i--)
            {
                var child = _event.GetChild(i);
                child.SetParent(null, false); // childCount drops now; Destroy happens at frame end
                Destroy(child.gameObject);
            }
            _eventFocus = null;
            _autoCloseRoot = null;
        }

        // ---------------- Event screens ----------------

        // Kit "Screen / shard_*": the game stays visible under a dark wash, the shard art, team progress, CONTINUE.
        private void ShowShard(int index, int count)
        {
            var root = EventLayer("Shard " + ShardNames[index], Hex("#070913b0"));
            var f = Frame(root);
            Art(f, "Shard art", LoadTexture("Shard" + index), 241, 108, 798, 499, cover: false);
            var box = Panel(f, "Shared progress", 501, 33, 278, 65, Hex("#0d121ceb"), Hex("#425478"), 1f);
            float[] xs = { 25, 57, 98, 132 };
            for (int i = 0; i < 4; i++) Fragment(box, i, (_mask & (1 << i)) != 0, xs[i], 12);
            Label(box, "Count", $"{count} / 4", 170, 24, 89, 20, 14, ShardColors[index], align: TextAlignmentOptions.Top);
            Label(f, "Moment", ShardMoments[index], 0, 572, 1280, 15, 11, Hex("#b2c2d6"), align: TextAlignmentOptions.Top);
            Label(f, "Shard", $"SHARD {ShardNumerals[index]}  /  {ShardNames[index]}", 0, 607, 1280, 29, 21, ShardColors[index],
                align: TextAlignmentOptions.Top);
            FocusEvent(KitButton(f, "CONTINUE", PixelButton.Variant.Primary, 1008, 622, 224, 54, Next));
            _autoCloseRoot = root.gameObject;
            _autoCloseAt = Time.unscaledTime + ShardPopupSeconds;
        }

        // Kit "Screen / gather|seal|gate": full artwork, dark lower band, chapter chip, title, line, one button.
        private void ShowStory(string art, string chip, string title, string body, string button, bool progress)
        {
            var root = EventLayer(title, ScreenBg);
            var f = Frame(root);
            Art(f, "Artwork", LoadTexture(art), 0, 0, 1280, 720);
            var band = Hex("#090d17");
            Shade(f, "Lower band", 0, 440, 1280, 280, Direction.TopToBottom, A(band, 0f), A(band, 0.84f), band);
            var c = Panel(f, "Chip", 48, 38, 425, 48, Hex("#101621"), Hex("#3d4d66"));
            Label(c, "Chip text", chip, 15, 14, 397, 18, 13, Title);
            if (progress)
            {
                var box = Box(f, "Fragments", 980, 38, 252, 48, Hex("#0f1420")).transform;
                for (int i = 0; i < 4; i++) Fragment(box, i, true, 14 + 60 * i, 4);
            }
            Label(f, "Title", title, 48, 545, 930, 33, 24, Title);
            Label(f, "Body", body, 48, 611, 888, 25, 18, Paper, false);
            FocusEvent(KitButton(f, button, PixelButton.Variant.Primary, 1010, 622, 224, 54, Next));
        }

        // Kit "Screen / victory".
        private void ShowVictory() => ShowVictory("GUARDIAN DEFEATED", "The Guardian has fallen.", "ANCIENT SEAL RESTORED", true);

        private void ShowVictory(string eyebrow, string line, string result, bool fragments)
        {
            var root = EventLayer("Victory", ScreenBg);
            var f = Frame(root);
            Art(f, "Treasure", LoadTexture("Victory"), 184, 40, 1136, 638);
            var dark = Hex("#080d16");
            Shade(f, "Vignette", 184, 40, 1096, 638, Direction.Radial, A(dark, 0f), A(dark, 0.22f), A(dark, 0.48f));
            Shade(f, "Left fade", 184, 40, 340, 638, Direction.LeftToRight, ScreenBg, A(ScreenBg, 0.92f), A(ScreenBg, 0f));
            Shade(f, "Top fade", 184, 40, 1096, 42, Direction.TopToBottom, ScreenBg, A(ScreenBg, 0f));
            Shade(f, "Bottom fade", 140, 632, 1140, 46, Direction.TopToBottom, A(ScreenBg, 0f), ScreenBg);
            var g = Group(f, "Victory results", 75, 150, 655, 432);
            Box(g, "Top rule", 0, 28, 47, 4, Title);
            Label(g, "Eyebrow", eyebrow, 0, 0, 560, 18, 13, Title);
            Label(g, "Heading", "VICTORY", 0, 55, 620, 70, 51, Title);
            Label(g, "Line", line, 0, 133, 470, 30, 22, Hex("#f2eee3"), false, bold: true);
            Box(g, "Results line", 0, 195, 430, 1, Hex("#384a63"));
            Label(g, "Seal", result, 0, 220, 565, 18, 13, Teal);
            if (fragments)
            {
                Label(g, "Fragments text", $"Shared fragments collected  ·  {Count(_mask | 8)} / 4", 0, 253, 440, 24, 17, Hex("#b5c2d6"), false);
                for (int i = 0; i < 4; i++) Fragment(g, i, (_mask & (1 << i)) != 0 || i == 3, 47 * i, 292);
            }
            FocusEvent(KitButton(g, "VIEW PROGRESS", PixelButton.Variant.Primary, 0, 365, 224, 54, Next));
        }

        // Kit "31 CHAPTER 1 / THE ROAD BELOW": BACK TO MENU leaves the room.
        private void ShowProgress()
        {
            Action nextMap = null;
            string note = null;
            PixelButton focus = null;
            // After THE DESCENT the next playable map is MAYA TEMPLE: the host loads it for both machines
            // (the scene load clears these screens). It needs two players, so solo stays on the menu button.
            if (!MayaTemple.IsActive && MayaTemple.MapIndex < RunDirector.PlayableMaps && _service)
            {
                bool partner = PlayerRegistry.All.Count >= 2;
                if (_service.State == SessionState.Hosting && partner)
                    nextMap = () =>
                    {
                        if (focus) focus.interactable = false; // one load; the scene change clears this screen
                        if (!MayaTemple.ServerLoad(Unity.Netcode.NetworkManager.Singleton))
                        {
                            Debug.LogWarning("[LD] NEXT MAP: the Maya Temple could not be loaded.");
                            GameEvents.RaiseNotify("MAYA TEMPLE COULD NOT BE LOADED", 3f);
                            if (focus) focus.interactable = true;
                        }
                    };
                else if (_service.State == SessionState.Client) note = "THE HOST STARTS THE NEXT MAP";
                else if (_service.State == SessionState.Solo) note = "MAYA TEMPLE NEEDS 2 PLAYERS (ONLINE ROOM)";
                else note = "WAITING FOR YOUR TEAMMATE";
            }
            focus = ChapterProgressScreen.Build(EventLayer("Chapter progress", ScreenBg), Leave, nextMap, note);
            FocusEvent(focus);
        }

        // Kit "Screen / defeat".
        private void ShowDefeat()
        {
            var root = EventLayer("Defeat", ScreenBg);
            var f = Frame(root);
            Art(f, "Corridor", LoadTexture("Defeat"), 0, 0, 1280, 720);
            Shade(f, "Vignette", 0, 0, 1280, 720, Direction.Radial, Hex("#160d1800"), Hex("#190e1a47"), Hex("#0a101ba6"));
            Shade(f, "Left fade", 0, 0, 795, 720, Direction.LeftToRight, Hex("#0b111ce3"), Hex("#13131fc2"), Hex("#26182459"), Hex("#21131f00"));
            var red = Hex("#ff807a");
            var g = Group(f, "Defeat results", 75, 221, 655, 432);
            Box(g, "Top rule", 0, 28, 47, 4, red);
            Label(g, "Eyebrow", "CO-OP RUN FAILED", 0, 0, 560, 18, 13, red);
            Label(g, "Heading", "DEFEAT", 0, 55, 620, 70, 51, red);
            Label(g, "Line", _partnerLost ? "Your teammate disconnected." : "Your team fell in the dungeon.",
                0, 133, 470, 30, 22, Hex("#f2eee3"), false, bold: true);
            Box(g, "Results line", 0, 195, 430, 1, Hex("#384a63"));
            FocusEvent(KitButton(g, "MAIN MENU", PixelButton.Variant.Secondary, 0, 224, 224, 54, Leave));
        }

        private RectTransform EventLayer(string name, Color fill)
        {
            var layer = Layer(_event, name, fill);
            layer.GetComponent<Image>().raycastTarget = true;
            return layer;
        }

        private void FocusEvent(Selectable button)
        {
            _eventFocus = button;
            if (!_pause.gameObject.activeSelf && !_leave.gameObject.activeSelf) Focus(button);
        }

        // Kit fragment icon: the coloured sprite when collected, the kit's outline when not (bottom-aligned, 40/42 px).
        private static void Fragment(Transform parent, int index, bool collected, float x, float y)
        {
            float h = collected ? 40f : 42f;
            Art(parent, "Fragment " + index, LoadTexture((collected ? "Fragment" : "FragmentOutline") + index),
                x, collected ? y + 1f : y, FragmentWidths[index], h, cover: false);
        }

        private static int Count(int mask)
        {
            int n = 0;
            for (int i = 0; i < 4; i++) if ((mask & (1 << i)) != 0) n++;
            return n;
        }

        // ---------------- Layout ----------------

        private void Build()
        {
            _canvas = AddCanvas(gameObject, 90); // above the HUD (10), below the main menu (100)
            _canvas.enabled = false;
            _root = Layer(transform, "Match");
            _event = Layer(_root, "Event");

            // Waiting / disconnected: top centre, below the HUD's top bar, does not block the game.
            _waiting = Frame(_root, "Waiting");
            var w = Dialog(_waiting, "Dialog", 388, 120, 163, Title, "WAITING FOR PLAYER", Title, "", out _waitTitle, out _waitBody);
            _waitStroke = w.GetComponent<Image>();
            KitButton(w, "COPY CODE", PixelButton.Variant.Primary, 22, 87, 224, 54,
                () => GUIUtility.systemCopyBuffer = _service ? _service.JoinCode : "");
            KitButton(w, "LEAVE ROOM", PixelButton.Variant.Secondary, 262, 87, 224, 54, OpenLeave);
            _waiting.gameObject.SetActive(false);

            _pause = Dim("Pause");
            var p = Dialog(Frame(_pause), "Dialog", 388, 278, 163, Hex("#677992"), "PAUSED", Title,
                "Your co-op match is still active.", out _, out _);
            _continue = KitButton(p, "CONTINUE", PixelButton.Variant.Primary, 22, 87, 224, 54, Close);
            KitButton(p, "LEAVE ROOM", PixelButton.Variant.Secondary, 262, 87, 224, 54, OpenLeave);

            _leave = Dim("Leave");
            var l = Dialog(Frame(_leave), "Dialog", 388, 278, 163, Title, "LEAVE ROOM?", Title,
                "You will return to the main menu.", out _, out _);
            _stay = KitButton(l, "STAY", PixelButton.Variant.Primary, 22, 87, 224, 54, Close);
            KitButton(l, "LEAVE ROOM", PixelButton.Variant.Secondary, 262, 87, 224, 54, Leave);
        }

        private RectTransform Dim(string name)
        {
            var layer = Layer(_root, name, Hex("#06090fb5")); // kit "Lớp phủ khi tạm dừng" #06090f @ 71 %
            layer.GetComponent<Image>().raycastTarget = true;
            layer.gameObject.SetActive(false);
            return layer;
        }
    }
}
