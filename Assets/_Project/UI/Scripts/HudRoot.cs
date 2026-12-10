using System.Collections.Generic;
using LastDescent.Boss;
using LastDescent.Core;
using LastDescent.Flow;
using LastDescent.Net;
using LastDescent.Player;
using LastDescent.Traps;
using PrimeTween;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using static LastDescent.UI.HudLayout;

namespace LastDescent.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed partial class HudRoot : MonoBehaviour
    {
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private Shader bitmapShader;
        [SerializeField] private Sprite reviveRing, warningVignette;
        private TMP_FontAsset _bitmapFont;
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private Sprite healthFrame, mapFrame, goldIcon;
        [Tooltip("Kit \"item_potion_hp\" (40 x 40): the potion beside each HP row, dimmed once drunk.")]
        [SerializeField, FormerlySerializedAs("emptyPotion")] private Sprite potionIcon;
        [SerializeField] private Sprite idleSlot, activeSlot, skillSlot;
        [SerializeField] private Sprite[] portraits, shards, emptyShards, shardEffects;

        private Canvas _canvas;
        private RectTransform _static, _dynamic, _popups;
        private PlayerAvatar _local, _partner;
        private HudPlayerRow _localRow, _partnerRow;
        private PlayerInputReader _input;
        private WeaponHolder _weapons;
        private TrapPlacer _traps;
        private GrenadeThrower _thrower;
        private Interactor _interactor;
        private Wallet _wallet;
        private PlayerMotor _motor;
        private float _dodgeReadyAt, _dodgeDuration;
        private int _visibleWeaponCount;
        private RunDirector _run;
        private RoundPhase _phase;
        private string _potionBinding;
        private TextMeshProUGUI _gold, _prompt, _resourceText, _resourceValue, _objective, _notice;
        private Meter _energyMeter, _coreMeter, _manaMeter;
        private TextMeshProUGUI _manaLabel;
        private string _resourceTitle;
        private float _resourceAmount, _resourceMax;
        private RectTransform _equipment;
        private readonly List<EquipmentSlot> _slots = new();
        private Image[] _shardImages;
        private Guardian _guardian;
        private SealCore _sealCore;
        private float _nextScan;
        private bool _lowHealth;
        private Tween _goldTween;
        private float _shownGold;
        private int _lastGold;

        private const string GameScenePath = "Assets/_Project/Scenes/Game.unity";
        private const string HudPrefabResource = "LastDescent/HUD";
        private const string HudPrefabAssetPath =
            "Assets/_Project/UI/Prefabs/Resources/LastDescent/HUD.prefab";
        private static bool _reportedPrefabFailure;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterSceneLoader()
        {
            _reportedPrefabFailure = false;
            SceneManager.sceneLoaded -= InstallForGameScene;
            SceneManager.sceneLoaded += InstallForGameScene;
            GameEvents.LocalPlayerSpawned -= EnsureHudForLocalPlayer;
            GameEvents.LocalPlayerSpawned += EnsureHudForLocalPlayer;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void InstallForInitiallyLoadedScenes()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                EnsureHud(SceneManager.GetSceneAt(i));
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        private static void RegisterEditorPlayModeHook()
        {
            UnityEditor.EditorApplication.playModeStateChanged -= OnEditorPlayModeChanged;
            UnityEditor.EditorApplication.playModeStateChanged += OnEditorPlayModeChanged;
        }

        private static void OnEditorPlayModeChanged(UnityEditor.PlayModeStateChange state)
        {
            if (state != UnityEditor.PlayModeStateChange.EnteredPlayMode) return;
            UnityEditor.EditorApplication.delayCall -= CheckEditorPlayModeHud;
            UnityEditor.EditorApplication.delayCall += CheckEditorPlayModeHud;
        }

        private static void CheckEditorPlayModeHud()
        {
            if (UnityEditor.EditorApplication.isPlaying)
                InstallForInitiallyLoadedScenes();
        }

        [UnityEditor.MenuItem("LastDescent/UI/Install HUD in Play Mode")]
        private static void InstallHudFromEditorMenu()
        {
            if (!UnityEditor.EditorApplication.isPlaying)
            {
                Debug.LogWarning("[HUD] Enter Play Mode in the Game scene first.");
                return;
            }

            var scene = SceneManager.GetActiveScene();
            if (!IsGameScene(scene))
            {
                Debug.LogWarning($"[HUD] Active scene is '{scene.path}'. Open {GameScenePath} to install the HUD.");
                return;
            }

            _reportedPrefabFailure = false;
            EnsureHud(scene);
        }
#endif

        private static void InstallForGameScene(Scene scene, LoadSceneMode mode)
            => EnsureHud(scene);

        private static void EnsureHudForLocalPlayer(GameObject player)
        {
            if (player && player.TryGetComponent<PlayerAvatar>(out var avatar) && avatar.IsDriver && !avatar.IsBot)
                EnsureHud(player.scene);
        }

        private static bool IsGameScene(Scene scene) =>
            scene.IsValid() && scene.isLoaded &&
            string.Equals(scene.path, GameScenePath, System.StringComparison.OrdinalIgnoreCase);

        private static void EnsureHud(Scene scene)
        {
            if (!IsGameScene(scene)) return;

            foreach (var root in scene.GetRootGameObjects())
                foreach (var hud in root.GetComponentsInChildren<HudRoot>())
                    if (hud.isActiveAndEnabled) return;

            var prefab = Resources.Load<GameObject>(HudPrefabResource);
#if UNITY_EDITOR
            if (!prefab)
                prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabAssetPath);
#endif
            if (!prefab || !prefab.activeSelf || !prefab.TryGetComponent<HudRoot>(out var prefabHud) || !prefabHud.enabled)
            {
                if (!_reportedPrefabFailure)
                {
                    _reportedPrefabFailure = true;
                    Debug.LogError(!prefab
                        ? $"[HUD] Could not load the prefab at {HudPrefabAssetPath}."
                        : $"[HUD] The prefab at {HudPrefabAssetPath} is inactive or lacks an enabled HudRoot.", prefab);
                }
                return;
            }

            var instance = Instantiate(prefab);
            instance.name = prefab.name;
            if (instance.gameObject.scene != scene)
                SceneManager.MoveGameObjectToScene(instance.gameObject, scene);
#if UNITY_EDITOR
            Debug.Log($"[HUD] Installed in {scene.path}.", instance);
#endif
        }

        private void Awake()
        {
            SetupFont();
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.pixelPerfect = true;
            _canvas.sortingOrder = 10;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = .5f;

            _static = Layer(transform, "HUD_Static");
            _dynamic = Layer(transform, "HUD_Dynamic");
            _popups = Layer(transform, "HUD_Popups");
            Picture(_static, "Health Backdrop", TopLeft, 249, -104, 428, 138, Ink);
            Panel(_static, "Health Frame", TopLeft, 249, -104, 450, 160, healthFrame);
            var health = Box(_dynamic, "Player Health", TopLeft, 249, -104, 450, 160);
            _localRow = new HudPlayerRow(health, font, portraits, potionIcon, reviveRing, true);
            _partnerRow = new HudPlayerRow(health, font, portraits, potionIcon, reviveRing, false);

            Picture(_static, "Map Backdrop", TopRight, -219, -94, 372, 124, Ink);
            Picture(_static, "Inventory Backdrop", TopRight, -219, -199, 372, 50, Ink);
            Panel(_static, "Map Frame", TopRight, -219, -94, 390, 140, mapFrame);
            Panel(_static, "Inventory Frame", TopRight, -219, -199, 390, 58, mapFrame);
            // UI kit "LD/HUD/Resources and Fragments": coin + "024", then four shard outlines that fill in
            // when collected. Shards are 40 px tall inside the 58 px frame so they never touch the border.
            var coin = Picture(_dynamic, "Gold Icon", TopRight, -370, -199, 34, 26, Color.white, goldIcon);
            coin.enabled = goldIcon;
            coin.preserveAspect = true;
            _gold = Label(_dynamic, font, "Wallet", TopRight, -326, -199, 40, 14, 11, TextAlignmentOptions.Left);
            _gold.color = Gold;
            _shardImages = new Image[4];
            float[] shardX = { -192, -154, -113.5f, -75.5f };
            for (int i = 0; i < _shardImages.Length; i++)
            {
                _shardImages[i] = Picture(_dynamic, $"Shard {i + 1}", TopRight, shardX[i], -199, 32, 40,
                    Color.white);
                _shardImages[i].preserveAspect = true;
            }

            _equipment = Box(_dynamic, "Equipment", Bottom, 0, SlotCenterY, 0, 0);
            // UI kit: ENERGY sits over the Attacker's weapon group, REMAINING over the Defender's traps.
            _energyMeter = new Meter(_dynamic, "Energy", Bottom, 42, 122, 350, 12, new Color32(148,64,221,255), true);
            _coreMeter = new Meter(_dynamic, "Seal Core", Bottom, 132, 122, 380, 12, new Color32(230,164,91,255), true);
            // The Defender's mana (traps, sticky bomb, slow net) sits left of the bar so it shows next to the core.
            _manaMeter = new Meter(_dynamic, "Mana", Bottom, -470, 122, 220, 12, new Color32(148,64,221,255), true);
            _manaLabel = Label(_dynamic, font, "Mana Value", Bottom, -470, 142, 220, 14, 12, TextAlignmentOptions.Center);
            _resourceText = Label(_dynamic, font, "Resource Title", Bottom, 0, 142, 200, 14, 12,
                TextAlignmentOptions.Left);
            _resourceValue = Label(_dynamic, font, "Resource Value", Bottom, 0, 142, 120, 14, 12,
                TextAlignmentOptions.Right);
            _prompt = Text(_dynamic, "Interact", Bottom, 0, 190, 840, 32, 13);
            _objective = Text(_dynamic, "Objective", Top, 0, -27, 880, 24, 9);
            _potionBinding = Binding("UsePotion");
            BuildMap();
            BuildPopups();
            SetVisible(false);
        }

        private void OnEnable()
        {
            GameEvents.LocalPlayerSpawned += LocalSpawned;
            PlayerRegistry.Added += RegistryChanged;
            PlayerRegistry.Removed += RegistryChanged;
            GameEvents.PhaseChanged += PhaseChanged;
            GameEvents.RoleAssigned += RoleAssigned;
            GameEvents.SealCoreChanged += SealCoreChanged;
            ListenForBoss(true);
            GameEvents.Notify += Notify;
            GameEvents.PlayerDowned += PlayerDowned;
            GameEvents.ReviveProgress += ReviveProgress;
            PlayerOptions.Changed += ApplyHudScale;
            ApplyHudScale();
            FindPlayers();
        }

        private void OnDisable()
        {
            GameEvents.LocalPlayerSpawned -= LocalSpawned;
            PlayerRegistry.Added -= RegistryChanged;
            PlayerRegistry.Removed -= RegistryChanged;
            GameEvents.PhaseChanged -= PhaseChanged;
            GameEvents.RoleAssigned -= RoleAssigned;
            GameEvents.SealCoreChanged -= SealCoreChanged;
            ListenForBoss(false);
            GameEvents.Notify -= Notify;
            GameEvents.PlayerDowned -= PlayerDowned;
            GameEvents.ReviveProgress -= ReviveProgress;
            PlayerOptions.Changed -= ApplyHudScale;
            BindLocal(null);
            BindPartner(null);
            BindRun(null);
            ClearEnemyBars();
        }

        // Settings "HUD scale" (0.5..1): a larger reference resolution draws the whole HUD smaller.
        private void ApplyHudScale()
        {
            if (TryGetComponent(out CanvasScaler scaler))
                scaler.referenceResolution = new Vector2(1920, 1080) / Mathf.Clamp(PlayerOptions.HudScale, 0.5f, 1f);
        }

        private void LocalSpawned(GameObject player)
        {
            if (player.TryGetComponent(out PlayerAvatar avatar)) BindLocal(avatar);
            FindPlayers();
        }

        private void RegistryChanged(IPlayerAvatar avatar) => FindPlayers();

        private void FindPlayers()
        {
            PlayerAvatar local = null;
            PlayerAvatar partner = null;
            foreach (var entry in PlayerRegistry.All)
            {
                if (entry is not PlayerAvatar player || !player) continue;
                if (player.IsDriver && !player.IsBot) local = player;
                else if (!partner) partner = player;
            }

            BindLocal(local);
            BindPartner(local ? partner : null);
        }

        private void BindPartner(PlayerAvatar avatar)
        {
            if (ReferenceEquals(_partner, avatar)) return;
            _partner = avatar;
            _partnerRow.Bind(avatar);
        }

        private void BindLocal(PlayerAvatar avatar)
        {
            if (ReferenceEquals(_local, avatar)) return;
            if (_local)
            {
                _local.RoleChanged -= LocalRoleChanged;
                if (_local.Health) _local.Health.Changed -= LocalHealthChanged;
            }
            _lowHealth = false;
            if (_weapons)
            {
                _weapons.WeaponsChanged -= WeaponsChanged;
                _weapons.EnergyChanged -= EnergyChanged;
            }
            if (_wallet) _wallet.Changed -= WalletChanged;
            if (_motor) _motor.DodgeStarted -= DodgeStarted;
            _dodgeReadyAt = _dodgeDuration = 0;
            if (_traps)
            {
                _traps.SelectedSlotChanged -= TrapSelected;
                _traps.PlacementValidityChanged -= PlacementChanged;
                _traps.ActionResult -= TrapResult;
                _traps.TrapsChanged -= TrapsChanged;
            }
            if (_thrower)
            {
                _thrower.SelectionChanged -= ThrowableSelected;
                _thrower.CountChanged -= ThrowableCount;
            }
            if (_interactor) _interactor.PromptChanged -= SetPrompt;
            HudPlayerRow.Stop(ref _goldTween);
            ResetPopups();

            _local = avatar;
            _localRow.Bind(avatar);
            _input = avatar ? avatar.GetComponent<PlayerInputReader>() : null;
            _weapons = avatar ? avatar.GetComponent<WeaponHolder>() : null;
            _traps = avatar ? avatar.GetComponent<TrapPlacer>() : null;
            _thrower = avatar ? avatar.GetComponent<GrenadeThrower>() : null;
            _interactor = avatar ? avatar.GetComponent<Interactor>() : null;
            _wallet = avatar ? avatar.Wallet : null;
            _motor = avatar ? avatar.GetComponent<PlayerMotor>() : null;
            _nextScan = 0;
            SetVisible(avatar);
            if (!avatar)
            {
                ClearEnemyBars();
                BindGuardian(null);
                _sealCore = null;
                return;
            }

            avatar.RoleChanged += LocalRoleChanged;
            if (avatar.Health)
            {
                avatar.Health.Changed += LocalHealthChanged;
                LocalHealthChanged(avatar.Health.Current, avatar.Health.Max);
            }
            if (_weapons)
            {
                _weapons.WeaponsChanged += WeaponsChanged;
                _weapons.EnergyChanged += EnergyChanged;
            }
            if (_wallet) _wallet.Changed += WalletChanged;
            if (_motor) _motor.DodgeStarted += DodgeStarted;
            if (_traps)
            {
                _traps.SelectedSlotChanged += TrapSelected;
                _traps.PlacementValidityChanged += PlacementChanged;
                _traps.ActionResult += TrapResult;
                _traps.TrapsChanged += TrapsChanged;
            }
            if (_thrower)
            {
                _thrower.SelectionChanged += ThrowableSelected;
                _thrower.CountChanged += ThrowableCount;
            }
            if (_interactor) _interactor.PromptChanged += SetPrompt;

            _lastGold = _wallet ? _wallet.Get(Currency.Gold) : 0;
            SetGold(_lastGold);
            SetPrompt(_interactor ? _interactor.Current?.Prompt : null);
            BindRun(RunDirector.Instance);
            SyncPhase();
            BuildEquipment();
            RefreshResource();
            RefreshShards();
        }

        private void SetVisible(bool visible)
        {
            _canvas.enabled = visible;
            _static.gameObject.SetActive(visible);
            _dynamic.gameObject.SetActive(visible);
            _popups.gameObject.SetActive(visible);
        }

        private void LocalRoleChanged(PlayerRole role)
        {
            BuildEquipment();
            SetGold(_shownGold);
            SetObjective(_run ? _run.GuideStep : GuideStep.None);
            RefreshResource();
        }

        private void LocalHealthChanged(float current, float max) =>
            _lowHealth = current > 0 && max > 0 && current / max < .1f;

        private void RoleAssigned(GameObject player, PlayerRole role)
        {
            if (_local && player == _local.gameObject && role != PlayerRole.None) ShowRole(role);
        }

        private void BindRun(RunDirector run)
        {
            if (ReferenceEquals(_run, run)) return;
            if (_run) _run.GuideStepChanged -= SetObjective;
            _run = run;
            if (_run) _run.GuideStepChanged += SetObjective;
            SyncPhase();
            RefreshShards();
        }

        private void SyncPhase()
        {
            _phase = _run ? _run.Phase : RoundPhase.Lobby;
            SetObjective(_run ? _run.GuideStep : GuideStep.None);
            if (_local && _phase == RoundPhase.Round4Boss && !_bossStarted)
            {
                BindGuardian(FindAnyObjectByType<Guardian>());
                _bossStarted = _guardian && _guardian.IsEngaged;
            }
        }

        private void PhaseChanged(RoundPhase previous, RoundPhase current)
        {
            _phase = current;
            if (current != RoundPhase.Round4Boss)
            {
                _bossStarted = _bossFinished = false;
                _bossDeathUntil = 0;
                BindGuardian(null);
            }
            _sealCore = null;
            _nextScan = 0;
            if (!_local) return;
            RefreshResource();
            string banner = current switch
            {
                RoundPhase.Round1Easy => "ROUND 1\nEASY",
                RoundPhase.Round2Medium => "ROUND 2\nMEDIUM",
                RoundPhase.Round3Hard => "ROUND 3\nHARD",
                RoundPhase.Round4Boss => "ROUND 4\nBOSS",
                _ => ""
            };
            if (banner.Length > 0) ShowBanner(banner);
        }

        private void SetObjective(GuideStep step)
        {
            var role = _local ? _local.Role : PlayerRole.None;
            _objective.text = step switch
            {
                GuideStep.ToSplitGate => "RUN THROUGH THE GATE",
                GuideStep.DefendCorridor2 or GuideStep.DefendCorridor3 when role == PlayerRole.Defender =>
                    "PROTECT THE SEAL CORE",
                GuideStep.DefendCorridor2 or GuideStep.DefendCorridor3 when role == PlayerRole.Attacker =>
                    "DEFEAT MONSTERS AND COLLECT FRAGMENTS",
                GuideStep.AttackerToRoom4 when role == PlayerRole.Attacker => "ADVANCE TO THE NEXT ROOM",
                GuideStep.ToTrader => "REGROUP AT THE TRADER",
                GuideStep.ToBossGate => "REACH THE BOSS GATE",
                _ => ""
            };
        }

        private void Update()
        {
            if (!_local) return;
            BindRun(RunDirector.Instance);
            if (Time.unscaledTime >= _nextScan)
            {
                _nextScan = Time.unscaledTime + .25f;
                ScanWorld();
                UpdateMapPlayers();
                RefreshResource();
                RefreshShards();
            }
            RefreshDodge();
            RefreshTrapCooldowns();
            UpdateBossAndWarning();
            UpdatePopups();
        }

        private void PlayerDowned(GameObject player)
        {
            if (_local && _local.gameObject == player) _localRow.SetDown();
            if (_partner && _partner.gameObject == player) _partnerRow.SetDown();
        }

        private void ReviveProgress(GameObject player, float progress)
        {
            if (_local && _local.gameObject == player) _localRow.Revive(progress);
            if (_partner && _partner.gameObject == player) _partnerRow.Revive(progress);
        }

        private void SetPrompt(string prompt)
        {
            string key = Binding("Interact");
            _prompt.text = string.IsNullOrEmpty(prompt) || key.Length == 0 ? prompt ?? "" : $"[{key}]  {prompt}";
        }

        private void WalletChanged(Currency currency, int value, int difference)
        {
            if (!_wallet) return;
            if (currency != Currency.Gold)
            {
                SetGold(_shownGold);
                RefreshEquipment();
                return;
            }
            int gold = _wallet.Get(Currency.Gold);
            HudPlayerRow.Stop(ref _goldTween);
            if (gold > _lastGold)
                _goldTween = Tween.Custom(_shownGold, gold, .32f, SetGold, useUnscaledTime: true);
            else SetGold(gold);
            _lastGold = gold;
            RefreshEquipment();
        }

        private void SetGold(float gold)
        {
            _shownGold = gold;
            int displayed = Mathf.RoundToInt(gold);
            _gold.text = displayed.ToString("000"); // UI kit "024". Scrap is retired: traps are paid with gold.
        }

        private void WeaponsChanged()
        {
            if (WeaponCount() != _visibleWeaponCount) BuildEquipment();
            else RefreshEquipment();
        }

        private void ThrowableSelected(GrenadeThrower.Throwable t) => RefreshEquipment();
        private void ThrowableCount(int count, int max) => RefreshEquipment();

        // Number bar after the weapons: Attacker [3] bomb; Defender [2] trap, [3] sticky bomb, [4] slow net.
        private int ExtraCount()
        {
            if (!_local) return 0;
            if (_local.Role == PlayerRole.Attacker) return _thrower ? 1 : 0;
            if (_local.Role == PlayerRole.Defender) return (_traps ? 1 : 0) + (_thrower ? 2 : 0);
            return 0;
        }

        private int WeaponCount()
        {
            if (!_weapons || !_local) return 0;
            if (_local.Role == PlayerRole.Attacker) return WeaponHolder.AttackerWeaponSlots;
            if (_local.Role == PlayerRole.Defender) return 1;
            for (int i = WeaponHolder.SlotCount - 1; i > 0; i--)
                if (_weapons.GetWeapon(i) != null) return i + 1;
            return 1;
        }

        private void EnergyChanged(int current, int max)
        {
            RefreshEquipment();
            RefreshResource();
        }

        private void SealCoreChanged(float current, float max)
        {
            if (!_local || _local.Role != PlayerRole.Defender) return;
            FindActiveCore();
            RefreshResource();
        }

        private void DodgeStarted()
        {
            _dodgeDuration = _motor && _motor.Settings ? _motor.Settings.DodgeCooldown : 0;
            _dodgeReadyAt = Time.time + _dodgeDuration;
        }

        // Shift skill of the current role (Dash for the Attacker, Armor for the Defender), via IPlayerSkill.
        private IPlayerSkill CurrentSkill()
        {
            if (!_local) return null;
            foreach (var skill in _local.GetComponents<IPlayerSkill>())
                if (skill.IsCurrent) return skill;
            return null;
        }

        private void RefreshDodge()
        {
            if (_slots.Count == 0) return;
            var slot = _slots[0];
            var skill = CurrentSkill();
            float remaining = skill != null ? skill.CooldownRemaining : Mathf.Max(0, _dodgeReadyAt - Time.time);
            float duration = skill != null ? skill.CooldownDuration : _dodgeDuration;
            bool cooling = duration > 0 && remaining > 0;
            slot.Cooldown.enabled = cooling && reviveRing;
            if (cooling)
                slot.Cooldown.fillAmount = Mathf.Ceil(remaining / duration * 48) / 48;
            string value = cooling ? Mathf.CeilToInt(remaining).ToString() : "";
            if (slot.Timer.text != value) slot.Timer.text = value;
        }
        private void TrapSelected(int slot, TrapDefinition definition) => RefreshEquipment();

        private void PlacementChanged(bool valid, BuildResult result) => RefreshEquipment();

        private void TrapResult(TrapPlacer.BuildAction action, BuildResult result)
        {
            if (result == BuildResult.NotEnoughScrap) Notify("NOT ENOUGH GOLD", 1.5f);
            else if (result == BuildResult.NotEnoughEnergy) Notify("NOT ENOUGH MANA", 1.5f);
        }

        private void TrapsChanged()
        {
            if (_local && _slots.Count != 1 + _visibleWeaponCount + ExtraCount())
                BuildEquipment();
            else RefreshEquipment();
        }

        // Defender: trap / sticky bomb / slow net cooldowns, shown like the skill cooldown.
        private void RefreshTrapCooldowns()
        {
            if (!_traps || !_local || _local.Role != PlayerRole.Defender) return;
            for (int t = 0; t < 3; t++)
            {
                int i = 1 + _visibleWeaponCount + t;
                if (i >= _slots.Count) return;
                var slot = _slots[i];
                var kind = t == 1 ? GrenadeThrower.Throwable.StickyBomb : GrenadeThrower.Throwable.SlowNet;
                float remaining = t == 0 ? _traps.CooldownRemaining(_traps.CurrentTrapIndex) : _thrower ? _thrower.CooldownRemaining(kind) : 0f;
                float duration = t == 0 ? _traps.CooldownDuration(_traps.CurrentTrapIndex) : _thrower ? _thrower.CooldownDuration(kind) : 0f;
                bool cooling = duration > 0f && remaining > 0f;
                slot.Cooldown.enabled = cooling && reviveRing;
                if (cooling) slot.Cooldown.fillAmount = Mathf.Ceil(remaining / duration * 48) / 48;
                string value = cooling ? Mathf.CeilToInt(remaining).ToString() : "";
                if (slot.Timer.text != value) slot.Timer.text = value;
            }
        }

        private void BuildEquipment()
        {
            foreach (var slot in _slots)
            {
                slot.Frame.gameObject.SetActive(false);
                Destroy(slot.Frame.gameObject);
            }
            _slots.Clear();
            var role = _local.Role;
            int trapCount = ExtraCount();
            int weaponCount = _visibleWeaponCount = WeaponCount();
            int count = 1 + weaponCount + trapCount;
            float[] left = SlotLefts(role, weaponCount, trapCount);
            for (int i = 0; i < count; i++)
            {
                var frame = Picture(_equipment, $"Equipment {i}", Center, left[i] + SlotWidth * .5f - 960, 0,
                    SlotWidth, SlotHeight, Ink);
                var icon = Picture(frame.transform, "Icon", Center, 0, -2, 40, 40, Color.white);
                icon.preserveAspect = true;
                // Kit: the slot number sits in the top-left corner; the Shift label is centred.
                var key = i == 0
                    ? Label(frame.transform, font, "Key", Center, 0, 2, 70, 14, 14, TextAlignmentOptions.Center)
                    : Label(frame.transform, font, "Key", Center, -17, 16, 40, 14, 14, TextAlignmentOptions.Left);
                key.textWrappingMode = TextWrappingModes.NoWrap;
                var detail = Text(frame.transform, "Detail", Center, 0, -23, 90, 12, 9);
                var cooldown = Radial(frame.transform, "Cooldown", Center, 0, -2, 40, reviveRing, Cyan);
                var timer = Text(frame.transform, "Cooldown Seconds", Center, 0, -2, 38, 14, 10);
                _slots.Add(new EquipmentSlot(frame, icon, key, detail, cooldown, timer));
            }
            RefreshEquipment();
        }

        private const float SlotWidth = 102, SlotHeight = 70, SlotCenterY = 54;

        // Left edges (1920 px reference) from the UI kit, Phase 04:
        //   pre-role  [Shift]819  [1]999
        //   Attacker  [Shift]617      [1]825 [2]952 [3]1079
        //   Defender  [Shift]599 [1]744      [2]943 [3]1081 [4]1220
        // Weapons step 127 px; traps step 138.5 px and start 97 px after the last weapon.
        private static float[] SlotLefts(PlayerRole role, int weaponCount, int trapCount)
        {
            const float weaponStep = 127, trapStep = 138.5f, trapGap = 97;
            var left = new float[1 + weaponCount + trapCount];
            float firstWeapon;
            switch (role)
            {
                case PlayerRole.Attacker: left[0] = 617; firstWeapon = 825; break;
                case PlayerRole.Defender: left[0] = 599; firstWeapon = 744; break;
                default:
                    left[0] = 960 - (SlotWidth * 2 + 78 + (weaponCount - 1) * weaponStep) * .5f;
                    firstWeapon = left[0] + SlotWidth + 78;
                    break;
            }
            for (int w = 0; w < weaponCount; w++) left[1 + w] = firstWeapon + w * weaponStep;
            float firstTrap = firstWeapon + (weaponCount - 1) * weaponStep + SlotWidth + trapGap;
            for (int t = 0; t < trapCount; t++) left[1 + weaponCount + t] = firstTrap + t * trapStep;
            return left;
        }

        private void RefreshEquipment()
        {
            if (!_local || _slots.Count == 0) return;
            Frame(_slots[0].Frame, skillSlot, new Color32(0,87,173,255));
            // The skill is Shift alone. "LEFT SHIFT" read as "Shift + left click", so show the kit's "Shift".
            string dodge = Binding("Dodge");
            _slots[0].Key.text = dodge.EndsWith("SHIFT") ? "Shift" : dodge;
            _slots[0].Icon.enabled = false;
            _slots[0].Detail.text = "";

            int weaponCount = _visibleWeaponCount;
            var thrown = _thrower ? _thrower.Selected : GrenadeThrower.Throwable.None;
            bool otherInHand = (_traps && _traps.Selected) || thrown != GrenadeThrower.Throwable.None;
            for (int i = 0; i < weaponCount; i++)
            {
                var definition = _weapons.GetWeapon(i)?.Definition;
                SetSlot(_slots[i + 1], Binding("SelectSlot", i), definition ? definition.Icon : null, "",
                    _weapons.ActiveSlot == i && !otherInHand, definition && definition.EnergyCost > _weapons.Energy);
            }

            int first = 1 + weaponCount;
            if (_slots.Count <= first) return;
            int mana = _weapons ? _weapons.Energy : 0;
            var bombIcon = BombIcon();
            if (_local.Role == PlayerRole.Attacker && _thrower)
            {
                SetSlot(_slots[first], Binding("SelectSlot", 2), bombIcon, $"x{_thrower.Count}",
                    thrown == GrenadeThrower.Throwable.Bomb, _thrower.Count <= 0);
                return;
            }
            if (_local.Role != PlayerRole.Defender) return;
            if (_traps)
            {
                // Key 2: the trap in hand (or the one used last); press 2 again to switch kind.
                var trap = _traps.GetTrap(_traps.CurrentTrapIndex);
                int cost = TrapPlacer.ManaCost(trap);
                bool selected = _traps.Selected;
                bool blocked = trap && (mana < cost || _traps.CooldownRemaining(_traps.CurrentTrapIndex) > 0f
                    || (selected && _traps.Preview != BuildResult.Ok));
                SetSlot(_slots[first], Binding("SelectSlot", 1), trap ? trap.Icon : null, trap ? $"{cost} MP" : "", selected, blocked);
            }
            if (_thrower && _slots.Count > first + 2)
            {
                var net = _traps && _traps.Loadout ? _traps.Loadout.Get(2) : null; // bramble art reads as a net
                int sticky = _thrower.ManaCost(GrenadeThrower.Throwable.StickyBomb), slow = _thrower.ManaCost(GrenadeThrower.Throwable.SlowNet);
                SetSlot(_slots[first + 1], Binding("SelectSlot", 2), bombIcon, $"{sticky} MP",
                    thrown == GrenadeThrower.Throwable.StickyBomb, mana < sticky);
                SetSlot(_slots[first + 2], Binding("SelectSlot", 3), net ? net.Icon : bombIcon, $"{slow} MP",
                    thrown == GrenadeThrower.Throwable.SlowNet, mana < slow);
            }
        }

        private Sprite _bombIcon;

        private Sprite BombIcon()
        {
            if (_bombIcon) return _bombIcon;
            if (_weapons && _weapons.Database)
                foreach (var g in _weapons.Database.OfType<GrenadeDefinition>())
                    if (g.Icon) return _bombIcon = g.Icon;
            return null;
        }

        // Kit: the slot in hand has the gold frame (Frame/Selected), every other slot the grey one (Frame/Idle).
        // A slot that cannot be used right now (no energy, gold or cooldown) only dims its icon.
        private void SetSlot(EquipmentSlot slot, string key, Sprite icon, string detail, bool selected, bool blocked)
        {
            var sprite = selected ? activeSlot : idleSlot;
            Color fallback = selected ? new Color32(230,161,0,255) : new Color32(84,84,84,255);
            if (slot.Frame.sprite != sprite || slot.Frame.color != (sprite ? Color.white : fallback))
                Frame(slot.Frame, sprite, fallback);
            slot.Key.text = key;
            slot.Detail.text = detail;
            slot.Icon.sprite = icon;
            slot.Icon.enabled = icon;
            slot.Icon.color = new Color(1, 1, 1, blocked ? .35f : 1);
        }

        private void RefreshResource()
        {
            bool energy = _local && _local.Role == PlayerRole.Attacker && _weapons;
            bool mana = _local && _local.Role == PlayerRole.Defender && _weapons;
            _manaMeter.Rect.gameObject.SetActive(mana);
            _manaLabel.enabled = mana;
            if (mana)
            {
                _manaMeter.Set(_weapons.MaxEnergy > 0 ? (float)_weapons.Energy / _weapons.MaxEnergy : 0);
                _manaLabel.text = $"MANA {_weapons.Energy}/{_weapons.MaxEnergy}";
            }
            bool core = _local && _local.Role == PlayerRole.Defender && _sealCore && _sealCore.IsActive && _sealCore.Health
                && _phase is RoundPhase.Round2Medium or RoundPhase.Round3Hard;
            _energyMeter.Rect.gameObject.SetActive(energy);
            _coreMeter.Rect.gameObject.SetActive(core);
            _resourceText.enabled = _resourceValue.enabled = energy || core;
            if (energy)
                SetResource(_energyMeter, "ENERGY", _weapons.Energy, _weapons.MaxEnergy);
            if (core)
                SetResource(_coreMeter, "REMAINING", _sealCore.Health.Current, _sealCore.Health.Max);
        }

        // Kit: title on the left and value on the right of the row 20 px above the meter.
        private void SetResource(Meter meter, string title, float amount, float max)
        {
            if (_resourceTitle == title && _resourceAmount == amount && _resourceMax == max) return;
            meter.Set(max > 0 ? amount / max : 0);
            _resourceTitle = title;
            _resourceAmount = amount;
            _resourceMax = max;
            var position = meter.Rect.anchoredPosition;
            float half = meter.Rect.sizeDelta.x * .5f;
            _resourceText.rectTransform.anchoredPosition =
                new Vector2(position.x - half + _resourceText.rectTransform.sizeDelta.x * .5f, position.y + 20);
            _resourceValue.rectTransform.anchoredPosition =
                new Vector2(position.x + half - _resourceValue.rectTransform.sizeDelta.x * .5f, position.y + 20);
            _resourceText.text = title;
            _resourceValue.text = $"{amount:0}/{max:0}";
        }

        private void SetupFont()
        {
            if (!font || !font.sourceFontFile || !bitmapShader || !bitmapShader.isSupported) return;
            _bitmapFont = TMP_FontAsset.CreateFontAsset(font.sourceFontFile, 16, 2, GlyphRenderMode.RASTER_HINTED,
                1024, 1024, AtlasPopulationMode.Dynamic, false);
            if (!_bitmapFont) return;
            _bitmapFont.TryAddCharacters(" !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`"
                + "abcdefghijklmnopqrstuvwxyz{|}~\u2022\u2014");
            _bitmapFont.atlasTexture.filterMode = FilterMode.Point;
            font = _bitmapFont;
        }

        private string Binding(string actionName, int keyboardIndex = 0)
        {
            var action = inputActions ? inputActions.FindAction($"Player/{actionName}") : null;
            if (action == null) return "";
            for (int i = 0; i < action.bindings.Count; i++)
            {
                var path = action.bindings[i].effectivePath;
                if (path == null || (!path.StartsWith("<Keyboard>") && !path.StartsWith("<Mouse>"))) continue;
                if (keyboardIndex-- == 0)
                    return action.GetBindingDisplayString(i).ToUpperInvariant();
            }
            return "";
        }

        private TextMeshProUGUI Text(Transform parent, string name, Vector2 anchor,
            float x, float y, float w, float h, float size) =>
            Label(parent, font, name, anchor, x, y, w, h, size, TextAlignmentOptions.Center);

        private Image Panel(Transform parent, string name, Vector2 anchor,
            float x, float y, float w, float h, Sprite sprite = null)
        {
            var panel = Picture(parent, name, anchor, x, y, w, h, Ink);
            Frame(panel, sprite, Ink);
            return panel;
        }

        private sealed class EquipmentSlot
        {
            internal readonly Image Frame, Icon, Cooldown;
            internal readonly TextMeshProUGUI Key, Detail, Timer;

            internal EquipmentSlot(Image frame, Image icon, TextMeshProUGUI key, TextMeshProUGUI detail, Image cooldown, TextMeshProUGUI timer)
            {
                Cooldown = cooldown;
                Timer = timer;
                Frame = frame;
                Icon = icon;
                Key = key;
                Detail = detail;
            }
        }
    }

    internal static class HudLayout
    {
        internal static readonly Vector2 TopLeft = new(0, 1);
        internal static readonly Vector2 TopRight = Vector2.one;
        internal static readonly Vector2 Top = new(.5f, 1);
        internal static readonly Vector2 Bottom = new(.5f, 0);
        internal static readonly Vector2 Center = new(.5f, .5f);
        internal static readonly Color Ink = new(.04f, .04f, .08f, .92f);
        internal static readonly Color Gold = new Color32(255,189,89,255);
        internal static readonly Color Red = new Color32(255,49,49,255);
        internal static readonly Color Cyan = new Color32(92,225,230,255);
        internal static readonly Color Grey = new Color32(199,189,197,255);

        internal static RectTransform Box(Transform parent, string name, Vector2 anchor,
            float x, float y, float width, float height)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, y);
            return rect;
        }

        internal static RectTransform Layer(Transform parent, string name)
        {
            var rect = Box(parent, name, Center, 0, 0, 0, 0);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.gameObject.AddComponent<Canvas>();
            return rect;
        }

        internal static Image Picture(Transform parent, string name, Vector2 anchor, float x, float y,
            float width, float height, Color color, Sprite sprite = null)
        {
            var image = Box(parent, name, anchor, x, y, width, height).gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.sprite = sprite;
            image.color = color;
            return image;
        }

        internal static Image Radial(Transform parent, string name, Vector2 anchor, float x, float y,
            float size, Sprite sprite, Color color)
        {
            var image = Picture(parent, name, anchor, x, y, size, size, color, sprite);
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Radial360;
            image.fillOrigin = (int)Image.Origin360.Top;
            image.enabled = false;
            return image;
        }

        internal static void Frame(Image image, Sprite sprite, Color fallback)
        {
            image.sprite = sprite;
            image.type = sprite && sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            image.color = sprite ? Color.white : fallback;
            if (image.type == Image.Type.Sliced)
            {
                var size = image.rectTransform.sizeDelta;
                image.pixelsPerUnitMultiplier = Mathf.Max(1,
                    sprite.rect.width / size.x, sprite.rect.height / size.y);
            }
        }

        internal static TextMeshProUGUI Label(Transform parent, TMP_FontAsset font, string name, Vector2 anchor,
            float x, float y, float width, float height, float size, TextAlignmentOptions alignment)
        {
            var label = Box(parent, name, anchor, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
            if (font) label.font = font;
            label.fontSize = size;
            label.alignment = alignment;
            label.raycastTarget = false;
            label.richText = false;
            ScaledText.Attach(label);
            return label;
        }

        internal sealed class Meter
        {
            // UI kit meter: dark track (#141723) with a 2 px grey rim (#8790a8) and rounded ends.
            private const int RimWidth = 2;
            private static readonly Color32 Track = new(20,23,35,255), Rim = new(135,144,168,255);

            private readonly Image _fill;
            private readonly float _width;
            private readonly bool _rounded;
            internal readonly RectTransform Rect;

            /// <param name="rounded">Kit style: rounded ends and a 2 px rim; the fill stays inside the rim.</param>
            internal Meter(Transform parent, string name, Vector2 anchor, float x, float y, float width,
                float height, Color color, bool rounded = false)
            {
                _width = width;
                _rounded = rounded;
                if (!rounded)
                {
                    Rect = Picture(parent, name, anchor, x, y, width, height, Ink).rectTransform;
                    _fill = Picture(Rect, "Fill", new Vector2(0, .5f), 0, 0, 0, height, color);
                    _fill.rectTransform.pivot = new Vector2(0, .5f);
                    return;
                }

                int w = Mathf.RoundToInt(width), h = Mathf.RoundToInt(height);
                Rect = Picture(parent, name, anchor, x, y, width, height, Color.white,
                    Pill(w, h, Track, Rim, RimWidth)).rectTransform;
                _fill = Picture(Rect, "Fill", Center, 0, 0, width - RimWidth * 2, height - RimWidth * 2, color,
                    Pill(w - RimWidth * 2, h - RimWidth * 2, Color.white, Color.white, 0));
                _fill.type = Image.Type.Filled;
                _fill.fillMethod = Image.FillMethod.Horizontal;
                _fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            }

            internal Color Color { set => _fill.color = value; }

            internal void Set(float fraction)
            {
                if (_rounded) _fill.fillAmount = Mathf.Clamp01(fraction);
                else _fill.rectTransform.SetSizeWithCurrentAnchors(
                    RectTransform.Axis.Horizontal, _width * Mathf.Clamp01(fraction));
            }

            // A width x height capsule drawn pixel by pixel (point filtered, one texel per reference pixel).
            private static Sprite Pill(int width, int height, Color32 inside, Color32 rim, int rimWidth)
            {
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp
                };
                float radius = height * .5f;
                var pixels = new Color32[width * height];
                for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    float px = x + .5f, dy = y + .5f - radius;
                    float dx = Mathf.Max(0, Mathf.Max(radius - px, px - (width - radius)));
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    pixels[y * width + x] = distance > radius ? new Color32(0, 0, 0, 0)
                        : distance > radius - rimWidth ? rim : inside;
                }
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(.5f, .5f), 100);
            }
        }
    }

    internal sealed class HudPlayerRow
    {
        private readonly TextMeshProUGUI _label;
        private readonly TextMeshProUGUI _value;
        private readonly TextMeshProUGUI _revive;
        private readonly Image _reviveMeter;
        private readonly Image _portrait;
        private readonly Image _potion;
        private readonly TextMeshProUGUI _potionCount;
        private readonly Meter _meter;
        private readonly Meter _ghost;
        private readonly bool _isLocal;
        private readonly Sprite[] _portraits;
        private readonly Sprite _potionIcon;
        private PlayerAvatar _avatar;
        private Health _health;
        private PotionSlot _potions;
        private Tween _healthTween, _ghostTween, _potionTween;
        private float _shown, _shownGhost;
        private bool _down;

        internal HudPlayerRow(Transform parent, TMP_FontAsset font, Sprite[] portraits,
            Sprite potion, Sprite ring, bool isLocal)
        {
            _portraits = portraits;
            _potionIcon = potion;
            _isLocal = isLocal;
            // UI kit "HP / Bản thân và đồng đội" (450x160 frame, offsets from its centre). The teammate row is
            // 62 px lower. Portrait and bar keep their size before and after the role split.
            float y = isLocal ? 0 : -62;
            _portrait = Picture(parent, "Portrait", Center, -183.5f, y + 30.5f, 43, 45, Color.white);
            _portrait.preserveAspect = true;
            _label = Label(parent, font, "Name", Center, -47, y + 43, 220, 14, 12, TextAlignmentOptions.Left);
            _label.textWrappingMode = TextWrappingModes.NoWrap;
            _value = Label(parent, font, "Health Value", Center, 107, y + 43, 84, 14, 12,
                TextAlignmentOptions.Right);
            _value.textWrappingMode = TextWrappingModes.NoWrap;
            _value.color = new Color32(241,234,242,255);
            float height = isLocal ? 16 : 12;
            _ghost = new Meter(parent, "Health Trail", Center, 3, y + (isLocal ? 20 : 22), 320, height, Color.white, true);
            _meter = new Meter(_ghost.Rect, "Health", Center, 0, 0, 320, height, Grey, true);
            _meter.Rect.GetComponent<Image>().color = Color.clear;
            // Kit "Potion HP": 40 x 40 at the right end of the row, with the carried count in its lower-right corner.
            _potion = Picture(parent, "Potion", Center, 191, y + 30, 40, 40, Color.white);
            _potion.preserveAspect = true;
            _potionCount = Label(parent, font, "Potion Count", Center, 203, y + 15, 24, 12, 10, TextAlignmentOptions.Right);
            _potionCount.textWrappingMode = TextWrappingModes.NoWrap;
            _potionCount.color = new Color32(241,234,242,255);
            _reviveMeter = Radial(parent, "Revive Progress", Center, -183.5f, y + 30.5f, 48, ring, Cyan);
            _revive = Label(parent, font, "Revive Percentage", Center, -183.5f, y + 30.5f, 64, 16, 9,
                TextAlignmentOptions.Center);
            Revive(0);
        }

        internal void Bind(PlayerAvatar avatar)
        {
            Unbind();
            _avatar = avatar;
            _health = avatar ? avatar.Health : null;
            _potions = avatar ? avatar.GetComponent<PotionSlot>() : null;
            _down = _health && !_health.IsAlive;
            if (_avatar) _avatar.RoleChanged += RoleChanged;
            if (_health) _health.Changed += HealthChanged;
            if (_potions)
            {
                _potions.PotionChanged += PotionChanged;
                _potions.Drank += PotionDrank;
            }

            _shown = _shownGhost = _health ? _health.Fraction : 0;
            _meter.Set(_shown);
            _ghost.Set(_shownGhost);
            Refresh();
            PotionChanged(_potions ? _potions.Potion : null);
        }

        internal void Unbind()
        {
            if (_avatar) _avatar.RoleChanged -= RoleChanged;
            if (_health) _health.Changed -= HealthChanged;
            if (_potions)
            {
                _potions.PotionChanged -= PotionChanged;
                _potions.Drank -= PotionDrank;
            }

            Stop(ref _healthTween);
            Stop(ref _ghostTween);
            Stop(ref _potionTween);
            _avatar = null;
            _health = null;
            _potions = null;
            _down = false;
            Revive(0);
        }

        internal void SetDown()
        {
            _down = true;
            Refresh();
        }

        internal void Revive(float progress)
        {
            bool visible = _down && progress > 0 && progress < 1;
            _reviveMeter.enabled = visible && _reviveMeter.sprite;
            _revive.enabled = visible;
            if (!visible) return;
            _reviveMeter.fillAmount = progress;
            _revive.text = $"{progress:P0}";
        }

        internal static Color RoleColor(PlayerRole role) => role switch
        {
            PlayerRole.Attacker => Red,
            PlayerRole.Defender => Cyan,
            _ => Grey
        };

        private void RoleChanged(PlayerRole role) => Refresh();

        private void Refresh()
        {
            var role = _avatar ? _avatar.Role : PlayerRole.None;
            int index = role switch { PlayerRole.Attacker => 2, PlayerRole.Defender => 3, _ => _isLocal ? 0 : 1 };
            _portrait.sprite = _avatar && _portraits != null && index < _portraits.Length ? _portraits[index] : null;
            _portrait.enabled = _portrait.sprite;
            // The bar colour belongs to the row's role, whoever is watching: Attacker red, Defender cyan.
            _meter.Color = _down ? Grey : RoleColor(role);
            if (role == PlayerRole.None)
            {
                _label.text = _isLocal ? "YOU" : "TEAMMATE";
                _label.color = _isLocal ? Gold : new Color32(255,147,69,255);
            }
            else
            {
                _label.text = role.ToString().ToUpperInvariant() + (_isLocal ? "  \u2022  YOU" : "");
                _label.color = RoleColor(role);
            }
            _value.text = !_health ? "OFFLINE" : _down ? "DOWN" : $"{_health.Current:0}/{_health.Max:0}";
        }

        private void HealthChanged(float current, float max)
        {
            _down = current <= 0;
            if (!_down) Revive(0);
            Refresh();
            Stop(ref _healthTween);
            Stop(ref _ghostTween);
            float fraction = max > 0 ? current / max : 0;
            _healthTween = Tween.Custom(_shown, fraction, .15f, value =>
            {
                _shown = value;
                _meter.Set(value);
            }, useUnscaledTime: true);
            _ghostTween = Tween.Custom(_shownGhost, fraction, .42f, value =>
            {
                _shownGhost = value;
                _ghost.Set(value);
            }, useUnscaledTime: true);
        }

        // Reads the synced HasPotion (not the resolved definition, which can be null on a client without the id in its
        // item database). Kit "State=Potion Used": the icon stays, at 35% opacity.
        private void PotionChanged(PotionDefinition potion)
        {
            bool has = _potions && _potions.HasPotion;
            if (has) Stop(ref _potionTween);
            _potion.sprite = _potionIcon ? _potionIcon : potion ? potion.Icon : null;
            _potion.enabled = _avatar && _potion.sprite;
            _potion.color = new Color(1, 1, 1, has ? 1 : UsedPotionAlpha);
            _potionCount.enabled = _potion.enabled;
            _potionCount.text = _potions ? _potions.Count.ToString() : "0"; // up to 2
        }

        private const float UsedPotionAlpha = .35f;

        private void PotionDrank(float healed)
        {
            Stop(ref _potionTween);
            _potionTween = Tween.Custom(0f, 1f, .36f, value =>
            {
                float flash = 1 - Mathf.Abs(Mathf.Repeat(value * 2, 1) * 2 - 1);
                _potion.color = new Color(1, 1, 1, Mathf.Lerp(UsedPotionAlpha, 1, flash));
            }, Ease.Linear, useUnscaledTime: true);
        }

        internal static void Stop(ref Tween tween)
        {
            if (tween.isAlive) tween.Stop();
            tween = default;
        }
    }
}
