using System.Collections.Generic;
using LastDescent.Bot;
using LastDescent.Core;
using LastDescent.Net;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace LastDescent.DebugTools
{
    /// <summary>
    /// Temporary IMGUI panel for testing (NOT the real UI). F1 toggles it.
    /// Shows session state and join code with Host / Join / Solo / Leave buttons, run state from GameEvents
    /// (phase, shards, seal core, boss armor, notifications), the local player's role/HP/Gold/Scrap,
    /// and cheats in the editor and development builds.
    /// </summary>
    public class DebugOverlay : MonoBehaviour
    {
        private const int MaxNotes = 6;

        [SerializeField] private bool _visible;
        [SerializeField] private Key _toggleKey = Key.F1;
        [SerializeField] private float _width = 330f;

        private readonly Queue<string> _notes = new();
        private RoundPhase _phase = RoundPhase.Lobby;
        private int _shards;
        private float _coreHp = -1f, _coreMax;
        private float _bossArmor = -1f; private int _bossPylons;
        private string _joinField = "";
        private RoundPhase _skipTarget = RoundPhase.Round1Easy;
        private Vector2 _scroll;
        private bool _busy;

        /// <summary>Show or hide the panel.</summary>
        public bool Visible { get => _visible; set => _visible = value; }

        private void OnEnable()
        {
            Subscribe();
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDisable()
        {
            Unsubscribe();
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        // GameEvents.ClearAll() may run on scene unload; resubscribe after every load.
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Unsubscribe();
            Subscribe();
            _phase = RoundPhase.Lobby; _shards = 0; _coreHp = -1f; _bossArmor = -1f;
        }

        private void Subscribe()
        {
            GameEvents.PhaseChanged += OnPhase;
            GameEvents.ShardCollected += OnShard;
            GameEvents.SealCoreChanged += OnCore;
            GameEvents.BossArmorChanged += OnArmor;
            GameEvents.Notify += OnNotify;
            GameEvents.RunEnded += OnRunEnded;
        }

        private void Unsubscribe()
        {
            GameEvents.PhaseChanged -= OnPhase;
            GameEvents.ShardCollected -= OnShard;
            GameEvents.SealCoreChanged -= OnCore;
            GameEvents.BossArmorChanged -= OnArmor;
            GameEvents.Notify -= OnNotify;
            GameEvents.RunEnded -= OnRunEnded;
        }

        private void OnPhase(RoundPhase prev, RoundPhase cur) => _phase = cur;
        private void OnShard(int index, int total) => _shards = total;
        private void OnCore(float cur, float max) { _coreHp = cur; _coreMax = max; }
        private void OnArmor(float fraction, int pylons) { _bossArmor = fraction; _bossPylons = pylons; }
        private void OnRunEnded(bool victory) => OnNotify(victory ? "RUN WON" : "RUN LOST", 5f);

        private void OnNotify(string text, float seconds)
        {
            _notes.Enqueue($"[{Time.time:0}] {text}");
            while (_notes.Count > MaxNotes) _notes.Dequeue();
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb[_toggleKey].wasPressedThisFrame) _visible = !_visible;
        }

        private void OnGUI()
        {
            if (!_visible) return;
            GUILayout.BeginArea(new Rect(10, 10, _width, Screen.height - 20), GUI.skin.box);
            _scroll = GUILayout.BeginScrollView(_scroll);
            GUILayout.Label("<b>LAST DESCENT — DEBUG (F1)</b>", Rich());
            DrawSession();
            DrawRun();
            DrawLocalPlayer();
            if (DebugCheats.Allowed) DrawCheats();
            DrawNotes();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawSession()
        {
            var svc = SessionService.Instance;
            GUILayout.Label("<b>Session</b>", Rich());
            if (!svc) { GUILayout.Label("No SessionService (add the NetworkBootstrap prefab)."); return; }

            GUILayout.Label($"State: {svc.State}   Mode: {svc.Mode}");
            if (!string.IsNullOrEmpty(svc.JoinCode))
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"Join code: <b>{svc.JoinCode}</b>", Rich());
                if (GUILayout.Button("Copy", GUILayout.Width(50))) GUIUtility.systemCopyBuffer = svc.JoinCode;
                GUILayout.EndHorizontal();
            }
            if (!string.IsNullOrEmpty(svc.LastError)) GUILayout.Label($"<color=#ff8080>{svc.LastError}</color>", Rich());

            bool offline = svc.State == SessionState.Offline && !_busy;
            GUI.enabled = offline;
            if (GUILayout.Button("Host Online")) Run(svc.CreateSessionAsync());
            GUILayout.BeginHorizontal();
            _joinField = GUILayout.TextField(_joinField, 12, GUILayout.Width(120));
            GUI.enabled = offline && Net.JoinCode.TryNormalize(_joinField, out _);
            if (GUILayout.Button("Join")) Run(svc.JoinByCodeAsync(_joinField));
            GUILayout.EndHorizontal();
            GUI.enabled = offline;
            if (GUILayout.Button("Solo with Bot")) svc.StartSoloWithBot();
            GUI.enabled = !offline && svc.State != SessionState.Leaving;
            if (GUILayout.Button("Leave")) Run(svc.LeaveAsync());
            GUI.enabled = true;
        }

        private void DrawRun()
        {
            GUILayout.Label("<b>Run</b>", Rich());
            GUILayout.Label($"Phase: {_phase}");
            GUILayout.Label($"Shards: {_shards}/4");
            GUILayout.Label(_coreHp >= 0f ? $"Seal core: {_coreHp:0}/{_coreMax:0}" : "Seal core: -");
            GUILayout.Label(_bossArmor >= 0f ? $"Boss armor: {_bossArmor:P0} ({_bossPylons} pylons)" : "Boss armor: -");
        }

        private void DrawLocalPlayer()
        {
            GUILayout.Label("<b>Players</b>", Rich());
            var local = LocalPlayer();
            if (local == null) { GUILayout.Label("No local player yet."); }
            else
            {
                var h = local.Health; var w = local.Wallet;
                GUILayout.Label($"Role: {local.Role}");
                GUILayout.Label(h ? $"HP: {h.Current:0}/{h.Max:0}" : "HP: -");
                GUILayout.Label(w ? $"Gold: {w.Gold}   Scrap: {w.Scrap}" : "Gold: -   Scrap: -");
            }
            foreach (var p in PlayerRegistry.All)
            {
                if (p == null || !p.gameObject || !IsBot(p)) continue;
                var brain = p.gameObject.GetComponent<BotBrain>();
                string hp = p.Health ? $"{p.Health.Current:0}/{p.Health.Max:0}" : "-";
                GUILayout.Label($"Bot: {p.Role}  HP {hp}  state {(brain ? brain.State.ToString() : "-")}");
            }
        }

        private void DrawCheats()
        {
            GUILayout.Label("<b>Cheats</b> (host only)", Rich());
            GUI.enabled = DebugCheats.CanRun;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+100 Gold")) DebugCheats.AddToAllPlayers(Currency.Gold, 100);
            if (GUILayout.Button("+100 Scrap")) DebugCheats.AddToAllPlayers(Currency.Scrap, 100);
            GUILayout.EndHorizontal();
            if (GUILayout.Button(DebugCheats.GodMode ? "God mode: ON" : "God mode: OFF")) DebugCheats.SetGodMode(!DebugCheats.GodMode);
            if (GUILayout.Button("Kill all enemies")) DebugCheats.KillAllEnemies();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("<", GUILayout.Width(25))) _skipTarget = Step(_skipTarget, -1);
            GUILayout.Label(_skipTarget.ToString(), GUILayout.Width(120));
            if (GUILayout.Button(">", GUILayout.Width(25))) _skipTarget = Step(_skipTarget, 1);
            if (GUILayout.Button("Skip")) DebugCheats.SkipToPhase(_skipTarget);
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Restart run")) NetworkSceneFlow.RequestRestart();
            GUI.enabled = true;
        }

        private void DrawNotes()
        {
            GUILayout.Label("<b>Notifications</b>", Rich());
            foreach (var n in _notes) GUILayout.Label(n);
        }

        private async void Run(System.Threading.Tasks.Task task)
        {
            _busy = true;
            try { await task; }
            catch (System.Exception e) { Debug.LogException(e); }
            finally { _busy = false; }
        }

        private static IPlayerAvatar LocalPlayer()
        {
            var nm = NetworkManager.Singleton;
            if (!nm || !nm.IsListening) return null;
            foreach (var p in PlayerRegistry.All)
                if (p != null && p.gameObject && p.OwnerClientId == nm.LocalClientId && !IsBot(p)) return p;
            return null;
        }

        private static bool IsBot(IPlayerAvatar p) => p.IsBot || BotMarker.IsBotObject(p.gameObject);

        private static RoundPhase Step(RoundPhase p, int dir)
        {
            int n = System.Enum.GetValues(typeof(RoundPhase)).Length;
            return (RoundPhase)(((int)p + dir + n) % n);
        }

        private static GUIStyle _rich;
        private static GUIStyle Rich() => _rich ??= new GUIStyle(GUI.skin.label) { richText = true };
    }
}
