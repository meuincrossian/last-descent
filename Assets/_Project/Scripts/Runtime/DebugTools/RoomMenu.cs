using System;
using System.Threading.Tasks;
using LastDescent.Core;
using LastDescent.Net;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LastDescent.DebugTools
{
    /// <summary>
    /// TEMPORARY start menu (IMGUI) until the real UI lands, modelled on the web prototype's start screen:
    /// create a room (shows a PIN to send to the friend), join with a PIN, or play with the bot.
    /// While a host waits for the second player it shows the PIN on top; Esc opens a small panel to leave the room.
    /// Creates itself after the first scene loads and survives scene reloads; draws nothing during test runs.
    /// </summary>
    public class RoomMenu : MonoBehaviour
    {
        private const float RefHeight = 900f;
        private const string Intro =
            "Two Dungeon Raiders start in the corridor before the role gate. Whoever runs through the gate first becomes the Attacker, " +
            "the other is the Defender. The Attacker clears the Medium Room, the Hard Room, then the Boss room; the Defender holds the corridor " +
            "behind with traps. Collect all 3 Seal Shards to open the Boss gate.";
        private const string AttackerText =
            "<b>ATTACKER · FIRST THROUGH THE GATE</b>\nThe Vanguard\n\n" +
            "Hold left mouse / Space to attack; aiming locks onto the nearest enemy. 3 weapon slots: slot 1 is a basic weapon (free), " +
            "slots 2–3 are stronger weapons that cost energy.\n\n" +
            "WASD move · Shift dash (4 s cooldown)\n1 2 3 pick weapon · F grenade\nE pick up / open chest · H drink potion";
        private const string DefenderText =
            "<b>DEFENDER · WHO STAYS BEHIND</b>\nThe Warden\n\n" +
            "Hold the corridor behind the Attacker. 3 trap slots come from the defense chest or the Trader; traps cost gold to place and each slot has a cooldown.\n\n" +
            "1 weapon · 2 3 4 pick trap · left click place, right click cancel\nShift arcane armor 5 s (6 s cooldown) · T send supplies\nE pick up / open chest · H drink potion";
        private const string Rules =
            "Rule: if one player goes down, both lose. Monsters drop gold, which flies to whoever killed them. " +
            "Both: G gives 20 gold. Esc: room menu. Keyboard and mouse required.";

        private static RoomMenu _instance;

        /// <summary>True while the UI kit main menu (LastDescent.UI.MainMenu) draws the start screen instead.</summary>
        public static bool StartMenuReplaced { get; set; }

        /// <summary>True while the UI kit in-match screens (LastDescent.UI.MatchScreens) draw the waiting panel and Esc menu instead.</summary>
        public static bool RoomScreensReplaced { get; set; }

        private SessionService _service;
        private string _code = "";
        private string _error = "";
        private bool _busy, _showGuide = true, _pausePanel;
        private GUIStyle _title, _small, _body, _card, _button, _field, _banner, _pin;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (_instance) return;
            var go = new GameObject(nameof(RoomMenu));
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<RoomMenu>();
        }

        // Command-line automation for smoke checks (two builds on one machine):
        //   -ld-host -ld-codefile <path>   create a room and write its PIN to the file
        //   -ld-joinfile <path>            wait for that file, then join with the PIN in it
        //   -ld-shot <path> [-ld-shotdelay <s>]  save a screenshot after the delay (default 10 s)
        //   -ld-shotevery <s> -ld-shotcount <n>  then keep saving <path>_1.png .. _n.png every <s> seconds
        //   -ld-solo / -ld-demo                  start Solo with Bot / let DemoAutopilot play the local player
        //   -ld-gun <WeaponDefinition name>      give that gun to the local player once they are the Attacker
        private string _autoJoinFile, _autoCodeFile, _shotPath, _autoGun;
        // -ld-boss: (solo, god mode) move both players into the boss room and start the fight (visual checks).
        private bool _autoBoss;
        private float _bossStep;
        private bool _autoHost, _autoSolo, _autoDemo, _autoDone, _shotDone, _codeWritten;
        private float _shotAt = 10f, _shotEvery, _drinkEvery, _nextDrink;
        private int _shotCount, _shotIndex;

        private void Start()
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length; i++)
            {
                string next = i + 1 < a.Length ? a[i + 1] : "";
                switch (a[i])
                {
                    case "-ld-host": _autoHost = true; break;
                    case "-ld-codefile": _autoCodeFile = next; break;
                    case "-ld-joinfile": _autoJoinFile = next; break;
                    case "-ld-shot": _shotPath = next; break;
                    case "-ld-shotdelay": float.TryParse(next, out _shotAt); break;
                    case "-ld-shotevery": float.TryParse(next, out _shotEvery); break;
                    case "-ld-shotcount": int.TryParse(next, out _shotCount); break;
                    case "-ld-solo": _autoSolo = true; break;
                    case "-ld-demo": _autoDemo = true; break;
                    case "-ld-gun": _autoGun = next; break;
                    case "-ld-boss": _autoBoss = true; break;
                    case "-ld-fxtest": _fxTest = 0; break;
                    case "-ld-drink": float.TryParse(next, out _drinkEvery); _nextDrink = 15f; break;
                }
            }
        }

        private void RunAutomation()
        {
            if (!_service) return;
            if (!_autoDone && _service.State == SessionState.Offline && Time.realtimeSinceStartup > 2f)
            {
                if (_autoHost) { _autoDone = true; Run(_service.CreateSessionAsync()); }
                else if (_autoSolo) { _autoDone = true; _service.StartSoloWithBot(); }
                else if (!string.IsNullOrEmpty(_autoJoinFile) && System.IO.File.Exists(_autoJoinFile))
                {
                    _autoDone = true;
                    _code = System.IO.File.ReadAllText(_autoJoinFile).Trim();
                    Run(_service.JoinByCodeAsync(_code));
                }
            }
            if (!_codeWritten && !string.IsNullOrEmpty(_autoCodeFile) && !string.IsNullOrEmpty(_service.JoinCode))
            {
                _codeWritten = true;
                System.IO.File.WriteAllText(_autoCodeFile, _service.JoinCode);
            }
            if (_autoDemo && _service.State == SessionState.Solo)
            {
                var demo = FindAnyObjectByType<DemoAutopilot>();
                if (demo && !demo.Active) demo.Begin();
            }
            if (!string.IsNullOrEmpty(_autoGun) && _service.State == SessionState.Solo) GiveGun();
            if (_autoBoss && _service.State == SessionState.Solo && PlayerRegistry.All.Count >= 2) StartBossCheck();
            if (_bossReportAt > 0f && Time.realtimeSinceStartup > _bossReportAt) { _bossReportAt = 0f; ReportBoss(); }
            RunFxTest();
            if (_service.State == SessionState.Solo) PreviewDrink();
            if (_shotDone && _shotIndex < _shotCount && _shotEvery > 0f && Time.realtimeSinceStartup > _shotAt + _shotEvery * (_shotIndex + 1))
            {
                _shotIndex++;
                ScreenCapture.CaptureScreenshot(_shotPath.Replace(".png", $"_{_shotIndex}.png"));
            }
            if (!_shotDone && !string.IsNullOrEmpty(_shotPath) && Time.realtimeSinceStartup > _shotAt)
            {
                _shotDone = true;
                ScreenCapture.CaptureScreenshot(_shotPath);
                Debug.Log($"[LD] RoomMenu: state {_service.State}, players {PlayerRegistry.All.Count}, code '{_service.JoinCode}', error '{_error}'");
            }
        }

        private float _bossReportAt;

        // -ld-fxtest: play each playtest-4 pixelfx beside the local player and screenshot it (visual check).
        private int _fxTest = -1;
        private float _fxNext;
        private static readonly string[] FxTestIds =
        {
            LastDescent.FX.PixelFxId.Quake, LastDescent.FX.PixelFxId.HeavyLanding, LastDescent.FX.PixelFxId.RuneCircle,
            LastDescent.FX.PixelFxId.BluntHit, LastDescent.FX.PixelFxId.Implosion,
            LastDescent.FX.PixelFxId.ClawSwipe, LastDescent.FX.PixelFxId.HeavyCleave, LastDescent.FX.PixelFxId.AcidSplash,
            LastDescent.FX.PixelFxId.SoulRise,
        };

        private void RunFxTest()
        {
            if (_fxTest < 0 || _service.State != SessionState.Solo || PlayerRegistry.All.Count < 2) return;
            if (_fxNext == 0f) _fxNext = Time.realtimeSinceStartup + 4f;
            if (Time.realtimeSinceStartup < _fxNext) return;
            if (_fxTest >= FxTestIds.Length) { _fxTest = -1; return; }
            Vector2 at = PlayerRegistry.All[0].gameObject.transform.position + new Vector3(2.5f, 0f);
            string id = FxTestIds[_fxTest];
            bool ok = LastDescent.FX.FXEvents.PixelFxRadius(id, at, 2.5f);
            Debug.Log($"[LD] FxTest: {id} played={ok}");
            if (!string.IsNullOrEmpty(_shotPath)) StartCoroutine(ShotLater(_shotPath.Replace(".png", $"_fx_{id}.png"), 0.35f));
            _fxTest++;
            _fxNext = Time.realtimeSinceStartup + 1.5f;
        }

        private System.Collections.IEnumerator ShotLater(string path, float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            ScreenCapture.CaptureScreenshot(path);
        }

        private void ReportBoss()
        {
            var v = FindAnyObjectByType<LastDescent.Boss.GuardianVisual>(FindObjectsInactive.Include);
            if (!v) { Debug.Log("[LD] BossCheck: no GuardianVisual"); return; }
            Debug.Log($"[LD] BossCheck: visual '{v.name}' active={v.gameObject.activeInHierarchy} pos={v.transform.position}");
            var cam = Camera.main;
            if (cam) Debug.Log($"[LD] BossCheck: camera '{cam.name}' pos={cam.transform.position} ortho={cam.orthographicSize} mask={cam.cullingMask} screenPos={cam.WorldToScreenPoint(v.transform.position)}");
            if (!string.IsNullOrEmpty(_shotPath)) ScreenCapture.CaptureScreenshot(_shotPath.Replace(".png", "_boss.png"));
            foreach (var sr in v.GetComponentsInChildren<SpriteRenderer>(true))
                Debug.Log($"[LD] BossCheck: sr '{sr.name}' enabled={sr.enabled} active={sr.gameObject.activeInHierarchy} sprite={(sr.sprite ? sr.sprite.name + " " + sr.sprite.rect : "null")} color={sr.color} bounds={sr.bounds} layer={sr.sortingLayerName}/{sr.sortingOrder} tex={(sr.sprite ? sr.sprite.texture.name + " " + sr.sprite.texture.format + " " + sr.sprite.texture.width + "x" + sr.sprite.texture.height : "-")} mat={(sr.sharedMaterial ? sr.sharedMaterial.name + "/" + sr.sharedMaterial.shader.name + " supported=" + sr.sharedMaterial.shader.isSupported : "null")} visible={sr.isVisible}");
        }

        private void StartBossCheck()
        {
            _bossReportAt = Time.realtimeSinceStartup + 8f;
            if (_bossStep == 0f) _bossStep = Time.realtimeSinceStartup + 3f;
            if (Time.realtimeSinceStartup < _bossStep) return;
            _autoBoss = false;
            DebugCheats.SetGodMode(true);
            int i = 0;
            foreach (var p in PlayerRegistry.All) p.ServerTeleport(new Vector2(182f + i++ * 1.2f, 31f));
            LastDescent.Boss.BossEncounter.Request();
            Debug.Log("[LD] RoomMenu: boss fight requested");
        }

        private void GiveGun()
        {
            foreach (var p in PlayerRegistry.All)
            {
                if (p.IsBot || p.Role != PlayerRole.Attacker) continue;
                var holder = p.gameObject.GetComponent<LastDescent.Player.WeaponHolder>();
                var all = Resources.FindObjectsOfTypeAll<LastDescent.Player.WeaponDefinition>();
                foreach (var def in all)
                    if (def.name == _autoGun && holder && holder.ServerReceive(def))
                    {
                        Debug.Log($"[LD] RoomMenu: gave {_autoGun}, active slot {holder.ActiveSlot}");
                        _autoGun = null;
                        return;
                    }
                Debug.Log($"[LD] RoomMenu: {_autoGun} not found among {all.Length} weapon definitions (holder {(bool)holder})");
                _autoGun = null;
                return;
            }
        }

        // -ld-drink <s>: play the potion drink animation on the local player every <s> seconds (visual check only).
        private void PreviewDrink()
        {
            if (_drinkEvery <= 0f || Time.realtimeSinceStartup < _nextDrink) return;
            _nextDrink = Time.realtimeSinceStartup + _drinkEvery;
            foreach (var p in PlayerRegistry.All)
                if (!p.IsBot) p.gameObject.SendMessage("Play", 25f, SendMessageOptions.DontRequireReceiver);
        }

        private void Update()
        {
            Bind(SessionService.Instance);
            RunAutomation();
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && InRoom && !RoomScreensReplaced) _pausePanel = !_pausePanel;
            if (!InRoom || RoomScreensReplaced) _pausePanel = false;
        }

        private void OnDestroy() => Bind(null);

        // SessionService lives in the scene and is recreated on every reload.
        private void Bind(SessionService service)
        {
            if (service == _service) return;
            if (_service) _service.Error -= OnError;
            _service = service;
            if (_service) _service.Error += OnError;
        }

        private void OnError(string message) => _error = message;

        private bool InRoom => _service && _service.State is SessionState.Hosting or SessionState.Client or SessionState.Solo;

        private void OnGUI()
        {
            if (!_service || IsTestRun()) return;
            InitStyles();
            float scale = Screen.height / RefHeight;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = RefHeight;

            switch (_service.State)
            {
                case SessionState.Offline:
                case SessionState.Initializing:
                case SessionState.Connecting:
                    if (!StartMenuReplaced) DrawStartMenu(w, h);
                    break;
                case SessionState.Hosting when PlayerRegistry.All.Count < 2 && !RoomScreensReplaced:
                    DrawWaiting(w);
                    break;
            }
            if (_pausePanel) DrawPausePanel(w, h);
            GUI.matrix = Matrix4x4.identity;
        }

        private void DrawStartMenu(float w, float h)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.82f);
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;

            float colW = Mathf.Min(1100f, w - 40f), x = (w - colW) * 0.5f;
            GUILayout.BeginArea(new Rect(x, 30f, colW, h - 60f));
            GUILayout.Label("PROTOTYPE · TẦNG 1 · MAP ANCIENTDUNGEON", _small);
            GUILayout.Label("Last Descent", _title);
            GUILayout.Label(Intro, _body);
            GUILayout.Space(14f);

            if (_showGuide)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(AttackerText, _card, GUILayout.Width(colW * 0.5f - 6f), GUILayout.Height(230f));
                GUILayout.Space(12f);
                GUILayout.Label(DefenderText, _card, GUILayout.Height(230f));
                GUILayout.EndHorizontal();
                GUILayout.Space(14f);
            }

            GUILayout.BeginVertical(_card);
            GUILayout.Label("<b>CHƠI 2 NGƯỜI · MÃ PIN</b>", _body);
            GUILayout.Label("One player creates a room and sends the code to the other. Same code, same game.", _body);
            GUILayout.Space(6f);

            GUI.enabled = !_busy && _service.State == SessionState.Offline;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Create room", _button, GUILayout.Width(220f))) Run(_service.CreateSessionAsync());
            GUILayout.Label("or enter code", _body, GUILayout.Width(120f));
            GUI.SetNextControlName("code");
            _code = GUILayout.TextField(_code, 12, _field, GUILayout.Width(200f)).ToUpperInvariant();
            bool enter = Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return
                         && GUI.GetNameOfFocusedControl() == "code";
            if (GUILayout.Button("Vào phòng", _button, GUILayout.Width(160f)) || enter) Run(_service.JoinByCodeAsync(_code));
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Play with bot", _button, GUILayout.Width(220f)))
            {
                _error = "";
                _service.StartSoloWithBot();
            }
            GUI.enabled = true;
            if (GUILayout.Button(_showGuide ? "Hide guide" : "Show guide", _button, GUILayout.Width(220f)))
                _showGuide = !_showGuide;
            GUILayout.EndHorizontal();

            string status = _service.State switch
            {
                SessionState.Initializing => "Signing in to Unity Services…",
                SessionState.Connecting => "Connecting to room…",
                _ => "",
            };
            if (status.Length > 0) GUILayout.Label(status, _body);
            if (_error.Length > 0) GUILayout.Label($"<color=#ff8080>{_error}</color>", _body);
            GUILayout.EndVertical();

            GUILayout.Space(10f);
            GUILayout.Label(Rules, _small);
            GUILayout.EndArea();
        }

        private void DrawWaiting(float w)
        {
            var r = new Rect(w * 0.5f - 330f, 150f, 660f, 170f); // below the HUD's top bar
            GUI.Box(r, GUIContent.none, _banner);
            GUILayout.BeginArea(new Rect(r.x + 16f, r.y + 10f, r.width - 32f, r.height - 20f));
            GUILayout.Label("Mã phòng:", _body);
            GUILayout.Label(_service.JoinCode, _pin);
            GUILayout.Label("Send this code to your friend. Waiting for player 2… (1/2)", _body);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Sao chép mã", _button, GUILayout.Width(180f))) GUIUtility.systemCopyBuffer = _service.JoinCode;
            if (GUILayout.Button("Close room", _button, GUILayout.Width(180f))) Run(_service.LeaveAsync());
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawPausePanel(float w, float h)
        {
            var r = new Rect(w * 0.5f - 200f, h * 0.5f - 110f, 400f, 220f);
            GUI.Box(r, GUIContent.none, _banner);
            GUILayout.BeginArea(new Rect(r.x + 20f, r.y + 16f, r.width - 40f, r.height - 32f));
            GUILayout.Label("<b>Menu phòng</b>", _body);
            if (!string.IsNullOrEmpty(_service.JoinCode)) GUILayout.Label($"Mã phòng: <b>{_service.JoinCode}</b>", _body);
            GUILayout.Label("The game keeps running while this menu is open.", _small);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Continue", _button)) _pausePanel = false;
            if (GUILayout.Button("Leave room", _button)) { _pausePanel = false; Run(_service.LeaveAsync()); }
            GUILayout.EndArea();
        }

        private async void Run(Task task)
        {
            _error = "";
            _busy = true;
            try { await task; }
            catch (Exception e) { _error = e.Message; }
            finally { _busy = false; }
        }

        private static bool IsTestRun() => GameObject.Find("Code-based tests runner") != null;

        private void InitStyles()
        {
            if (_title != null) return;
            // Unity's built-in IMGUI font has no Vietnamese glyphs in WebGL (no OS font fallback in a browser).
            var font = Resources.Load<Font>("Fonts/MenuFont");
            if (font) GUI.skin.font = font;
            _title = new GUIStyle(GUI.skin.label) { fontSize = 52, fontStyle = FontStyle.Bold, richText = true };
            _title.normal.textColor = new Color(1f, 0.85f, 0.45f);
            _small = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true, richText = true };
            _small.normal.textColor = new Color(0.75f, 0.75f, 0.75f);
            _body = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true, richText = true };
            _body.normal.textColor = Color.white;
            _card = new GUIStyle(GUI.skin.box) { fontSize = 16, wordWrap = true, richText = true, alignment = TextAnchor.UpperLeft, padding = new RectOffset(16, 16, 12, 12) };
            _card.normal.textColor = Color.white;
            _button = new GUIStyle(GUI.skin.button) { fontSize = 18, fixedHeight = 42f };
            _field = new GUIStyle(GUI.skin.textField) { fontSize = 22, fixedHeight = 42f, alignment = TextAnchor.MiddleCenter };
            _pin = new GUIStyle(GUI.skin.label) { fontSize = 40, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            _pin.normal.textColor = new Color(1f, 0.85f, 0.45f);
            _banner = new GUIStyle(GUI.skin.box);
            var bg = new Texture2D(1, 1);
            bg.SetPixel(0, 0, new Color(0.08f, 0.07f, 0.1f, 0.94f));
            bg.Apply();
            _banner.normal.background = bg;
        }
    }
}
