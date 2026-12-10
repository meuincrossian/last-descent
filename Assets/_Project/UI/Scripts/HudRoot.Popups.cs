using System.Collections.Generic;
using LastDescent.Boss;
using LastDescent.CameraSystem;
using LastDescent.Core;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static LastDescent.UI.HudLayout;

namespace LastDescent.UI
{
    public sealed partial class HudRoot
    {
        // UI kit "LD/Banner/Alert" variants, highest priority first ("11 MÁU THẤP KHI BOSS BÁO ĐÒN": the boss alert
        // wins over low HP, and WARNING! comes back once the windup ends).
        private enum Alert { None, BossIncoming, LowHealth, Upgrade }

        private static readonly Color AlertOrange = new Color32(255,138,61,255);
        private static readonly Color AlertRed = new Color32(250,55,64,255);
        private static readonly Color BossFill = new Color32(102,20,20,255);
        private static readonly Color LowHealthTint = new Color32(117,27,45,102);

        private readonly Queue<int> _pendingShards = new();
        private Image _warningBorder, _bossTint;
        private TextMeshProUGUI _alertTitle, _alertMessage;
        private Alert _alert;
        private Tween _roundTween, _roleTween, _shardFlight;
        private bool _bossStarted, _bossFinished;
        private float _bossDeathUntil;
        private CanvasGroup _round, _role, _shardPopup;
        private TextMeshProUGUI _roundLabel, _roundDifficulty, _roleLabel, _roleDetail, _bossTitle, _bossText;
        private Image _roleTop, _roleBottom, _shardImage, _shardShade;
        private RectTransform _menu;
        private TextMeshProUGUI _menuTitle;
        private Meter _bossHealth;
        private float _shardAt, _noticeUntil;
        private int _animatedShard = -1;
        private bool _ended;

        private void BuildPopups()
        {
            _warningBorder = Picture(_popups, "Warning Vignette", Center, 0, 0, 0, 0, Red, warningVignette);
            _warningBorder.rectTransform.anchorMin = Vector2.zero;
            _warningBorder.rectTransform.anchorMax = Vector2.one;
            _warningBorder.enabled = false;
            // Kit "08 BOSS CHUẨN BỊ TẤN CÔNG": light purple (#422464) fading down from the top edge, 245 px tall.
            _bossTint = Picture(_popups, "Boss Windup Tint", Top, 0, -122.5f, 0, 245, Color.white, TopGradient());
            StretchWidth(_bossTint.rectTransform);
            _bossTint.enabled = false;

            // Kit "LD/Bar/BossHP HUD" (600 x 48 at y 152 of the 1080 HUD): gold title, 600 x 24 rounded meter
            // filled #661414, value centred inside the meter.
            _bossTitle = Text(_dynamic, "Boss Title", Top, 0, -158.5f, 600, 13, 13);
            _bossTitle.color = Gold;
            _bossTitle.text = "BOSS HEALTH";
            _bossHealth = new Meter(_dynamic, "Boss Health", Top, 0, -188, 600, 24, BossFill, true);
            _bossText = Text(_dynamic, "Boss Value", Top, 0, -188, 600, 12, 8);
            _bossText.color = Gold;

            // Kit "LD/Banner/Alert" (1024 x 112 at y 26, text only): title at y 40, message below it.
            _alertTitle = Text(_popups, "Alert Title", Top, 0, -49, 600, 18, 18);
            _alertTitle.color = Gold;
            _alertMessage = Text(_popups, "Alert Message", Top, 0, -109, 860, 54, 15);
            _alertTitle.enabled = _alertMessage.enabled = false;
            _notice = Text(_popups, "Notification", Top, 0, -308, 870, 70, 13);
            _notice.color = Gold;

            // Kit Phase 04 "ROUND n / difficulty": plain text, top centre at y 27 and y 52, shown at round start.
            var round = Box(_popups, "Round Banner", Top, 0, -46.5f, 1920, 39);
            _round = round.gameObject.AddComponent<CanvasGroup>();
            _round.blocksRaycasts = false;
            round.gameObject.SetActive(false);
            _roundLabel = Text(round, "Round", Center, 0, 12, 1920, 15, 15);
            _roundLabel.color = Gold;
            _roundDifficulty = Text(round, "Difficulty", Center, 0, -12, 1920, 13, 13);
            _roundDifficulty.color = new Color32(242,237,245,255);

            var rolePanel = Panel(_popups, "Role Banner", Center, 0, 0, 0, 148);
            rolePanel.color = new Color(0, 0, 0, .8f);
            StretchWidth(rolePanel.rectTransform);
            _role = Group(rolePanel);
            _roleTop = Picture(_role.transform, "Top Rule", Top, 0, -2, 0, 4, Red);
            _roleBottom = Picture(_role.transform, "Bottom Rule", Bottom, 0, 2, 0, 4, Red);
            StretchWidth(_roleTop.rectTransform);
            StretchWidth(_roleBottom.rectTransform);
            _roleLabel = Text(_role.transform, "Assigned Role", Center, 0, 24, 1620, 48, 34);
            _roleLabel.richText = true;
            _roleDetail = Text(_role.transform, "Role Brief", Center, 0, -31, 1620, 54, 21);
            _roleDetail.color = Gold;

            _shardShade = Picture(_popups, "Shard Backdrop", Center, 0, 0, 0, 0, Color.clear);
            _shardShade.rectTransform.anchorMin = Vector2.zero;
            _shardShade.rectTransform.anchorMax = Vector2.one;
            // The image draws above the backdrop. The role banner can still draw above both.
            _shardShade.transform.SetAsFirstSibling();
            _shardImage = Picture(_popups, "Acquired Shard", Center, 0, 0, 300, 300, Color.white);
            _shardImage.preserveAspect = true;
            _shardPopup = Group(_shardImage);
            _role.transform.SetAsLastSibling();

            _menu = Panel(_popups, "Run Menu", Center, 0, 0, 500, 328).rectTransform;
            _menuTitle = Text(_menu, "Menu Title", Center, 0, 111, 460, 38, 22);
            _menuTitle.color = Gold;
            string pauseKey = Binding("Pause");
            if (pauseKey.Length > 0)
                Text(_menu, "Close", Center, 0, -22, 450, 56, 13).text = $"[{pauseKey}] CLOSE";
            string debugKey = Binding("ToggleDebug");
            if (debugKey.Length > 0)
                Text(_menu, "Session Controls", Center, 0, -98, 450, 56, 10).text =
                    $"[{debugKey}] SESSION CONTROLS";
            ResetPopups();
        }

        // Vertical gradient of the kit's purple tint (stops 0 / .36 / 1 from the top edge).
        private static Sprite TopGradient()
        {
            const int height = 64;
            Color top = new(.349f, .204f, .533f, .25f), mid = new(.259f, .141f, .392f, .17f), end = new(.259f, .141f, .392f, 0);
            var texture = new Texture2D(1, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < height; y++)
            {
                float t = 1 - (y + .5f) / height; // 0 at the top edge
                texture.SetPixel(0, y, t < .36f ? Color.Lerp(top, mid, t / .36f) : Color.Lerp(mid, end, (t - .36f) / .64f));
            }
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, 1, height), new Vector2(.5f, .5f), 100);
        }

        private static void StretchWidth(RectTransform rect)
        {
            rect.anchorMin = new Vector2(0, rect.anchorMin.y);
            rect.anchorMax = new Vector2(1, rect.anchorMax.y);
        }

        private static CanvasGroup Group(Image image)
        {
            var group = image.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.gameObject.SetActive(false);
            return group;
        }

        private void ToggleMenu()
        {
            if (!_ended) _menuTitle.text = "RUN MENU";
            _menu.gameObject.SetActive(!_menu.gameObject.activeSelf);
        }

        private void RunEnded(bool victory)
        {
            if (!_local) return;
            _ended = true;
            _menuTitle.text = victory ? "VICTORY" : "DEFEAT";
            _menu.gameObject.SetActive(true);
        }

        private void ResetPopups()
        {
            _ended = false;
            HudPlayerRow.Stop(ref _roundTween);
            HudPlayerRow.Stop(ref _roleTween);
            HudPlayerRow.Stop(ref _shardFlight);
            _warningBorder.enabled = false;
            _bossTint.enabled = false;
            ShowAlert(Alert.None);
            SetBossVisible(false);
            _pendingShards.Clear();
            _animatedShard = -1;
            _round.gameObject.SetActive(false);
            _objective.alpha = 1;
            _role.gameObject.SetActive(false);
            _shardPopup.gameObject.SetActive(false);
            _shardShade.enabled = false;
            _menu.gameObject.SetActive(false);
            _noticeUntil = 0;
            _notice.text = "";
        }

        private void ShowBanner(string message)
        {
            HudPlayerRow.Stop(ref _roundTween);
            int lineBreak = message.IndexOf('\n');
            _roundLabel.text = message.Substring(0, lineBreak);
            _roundDifficulty.text = message.Substring(lineBreak + 1);
            _round.alpha = 0;
            _round.gameObject.SetActive(true);
            // The banner takes the objective line's place at the top centre while it is shown.
            _roundTween = Tween.Custom(0f, 3.15f, 3.15f, age =>
            {
                _round.alpha = Fade(age, .3f, 2.8f, .35f);
                _objective.alpha = 1 - _round.alpha;
                if (age < 3.15f) return;
                _round.gameObject.SetActive(false);
                _objective.alpha = 1;
            }, Ease.Linear, useUnscaledTime: true);
        }

        private void ShowRole(PlayerRole role)
        {
            HudPlayerRow.Stop(ref _roleTween);
            bool attack = role == PlayerRole.Attacker;
            string name = attack ? "ATTACKER" : "DEFENDER";
            string color = attack ? "#FF3131" : "#5CE1E6";
            _roleLabel.text = $"YOU ARE THE <color={color}>{name}</color>!";
            _roleTop.color = _roleBottom.color = HudPlayerRow.RoleColor(role);
            _roleDetail.text = attack ? "fight monsters, collect fragments, and unlock the next rooms" :
                "Protect the corridor from monsters and collect fragments";
            _role.alpha = 0;
            _role.gameObject.SetActive(true);
            _roleTween = Tween.Custom(0f, 3.5f, 3.5f, age =>
            {
                _role.alpha = Fade(age, .25f, 3.25f, .25f);
                if (age >= 3.5f) _role.gameObject.SetActive(false);
            }, Ease.Linear, useUnscaledTime: true);
        }

        private void Notify(string message, float duration)
        {
            if (!_local) return;
            _notice.text = message ?? "";
            _noticeUntil = Time.unscaledTime + Mathf.Max(0, duration);
        }

        private void RefreshShards()
        {
            bool visible = _local && (_local.Role != PlayerRole.None || (_run && _run.Shards.Count > 0)
                || _pendingShards.Count > 0 || _animatedShard >= 0);
            for (int i = 0; i < _shardImages.Length; i++)
            {
                bool collected = _run && _run.Shards.Has(i) && _animatedShard != i && !_pendingShards.Contains(i);
                var sprite = AssetAt(collected ? shards : emptyShards, i);
                if (_shardImages[i].sprite != sprite) _shardImages[i].sprite = sprite;
                _shardImages[i].enabled = visible && sprite;
            }
        }

        private static Sprite AssetAt(Sprite[] assets, int index) =>
            assets != null && index >= 0 && index < assets.Length ? assets[index] : null;

        private void ShardCollected(int index, int total)
        {
            if (!_local || index < 0 || index >= _shardImages.Length || _animatedShard == index ||
                _pendingShards.Contains(index) || !AssetAt(shards, index)) return;
            _pendingShards.Enqueue(index);
            RefreshShards();
        }

        private void UpdatePopups()
        {
            float now = Time.unscaledTime;
            if (_notice.text.Length > 0 && now >= _noticeUntil) _notice.text = "";
            UpdateShardPopup(now);
        }

        private static float Fade(float age, float intro, float outro, float duration) =>
            Mathf.Clamp01(age / intro) * (1 - Mathf.Clamp01((age - outro) / duration));

        private void UpdateShardPopup(float now)
        {
            var rect = _shardImage.rectTransform;
            if (_animatedShard < 0 && _pendingShards.Count > 0)
            {
                _animatedShard = _pendingShards.Dequeue();
                _shardAt = now;
                _shardShade.color = Color.clear;
                _shardShade.enabled = true;
                _shardImage.sprite = AssetAt(shardEffects, _animatedShard) ?? AssetAt(shards, _animatedShard);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = new Vector2(300, 300);
                _shardPopup.gameObject.SetActive(true);
            }

            if (_animatedShard < 0 || _shardFlight.isAlive) return;
            float age = now - _shardAt;
            rect.localRotation = Quaternion.Euler(0, 0, age * 8);
            const float hold = 1.2f;
            const float fadeOut = .35f;
            float shadeAlpha = .55f * Fade(age, .25f, hold - fadeOut, fadeOut);
            _shardShade.color = new Color(0, 0, 0, shadeAlpha);
            if (age < hold) return;

            _shardShade.enabled = false;
            _shardImage.sprite = AssetAt(shards, _animatedShard);
            rect.localRotation = Quaternion.identity;
            int index = _animatedShard;
            _shardFlight = Tween.Custom(0f, 1f, .6f, flight =>
            {
                if (_animatedShard != index) return;
                var target = _popups.InverseTransformPoint(_shardImages[index].rectTransform.position);
                rect.anchoredPosition = Vector2.Lerp(Vector2.zero, target, flight);
                rect.sizeDelta = Vector2.one * Mathf.Lerp(300, 40, flight);
                if (flight < 1) return;
                _animatedShard = -1;
                _shardPopup.gameObject.SetActive(false);
                RefreshShards();
            }, Ease.OutCubic, useUnscaledTime: true);
        }

        private void ListenForBoss(bool subscribe)
        {
            if (subscribe)
            {
                BossEncounter.Started += BossStarted;
                BossEncounter.DeathStarted += BossDeathStarted;
                BossEncounter.Defeated += BossDefeated;
            }
            else
            {
                BossEncounter.Started -= BossStarted;
                BossEncounter.DeathStarted -= BossDeathStarted;
                BossEncounter.Defeated -= BossDefeated;
                BindGuardian(null);
            }
        }

        private void BossStarted()
        {
            _bossStarted = true;
            _bossFinished = false;
            _bossDeathUntil = 0;
            if (!_guardian) BindGuardian(FindAnyObjectByType<Guardian>());
        }

        private void BossDeathStarted(Vector2 position)
        {
            if (_guardian && _guardian.Definition)
                _bossDeathUntil = Time.time + _guardian.Definition.DeathSequenceDuration;
        }

        private void BossDefeated(Vector2 position)
        {
            _bossFinished = true;
            SetBossVisible(false);
        }

        private void BindGuardian(Guardian guardian)
        {
            if (ReferenceEquals(_guardian, guardian)) return;
            if (_guardian && _guardian.Health) _guardian.Health.Changed -= BossHealthChanged;
            if (_guardian) _guardian.ArmorChanged -= BossArmorChanged;
            _guardian = guardian;
            if (!_guardian || !_guardian.Health) return;
            _guardian.Health.Changed += BossHealthChanged;
            _guardian.ArmorChanged += BossArmorChanged;
            BossHealthChanged(_guardian.Health.Current, _guardian.Health.Max);
        }

        // Synced HP of the Guardian (max = BossDefinition.MaxHealth, set by the server at spawn). Current rounds up so a
        // living boss never reads 0.
        private void BossHealthChanged(float current, float max)
        {
            _bossHealth.Set(max > 0 ? current / max : 0);
            RefreshBossText();
        }

        // Pylon armor soaks hits before HP: show it on the bar, otherwise shots look like they do nothing.
        private void BossArmorChanged(float fraction, int pylons) => RefreshBossText();

        private void RefreshBossText()
        {
            if (!_guardian || !_guardian.Health) return;
            float current = _guardian.Health.Current, max = _guardian.Health.Max;
            string hp = $"{Mathf.CeilToInt(Mathf.Max(0, current))}/{Mathf.RoundToInt(max)}";
            float armor = _guardian.ArmorFraction;
            _bossText.text = armor > 0.005f ? $"{hp}   ARMOR {Mathf.CeilToInt(armor * 100f)}% - BREAK THE PYLONS" : hp;
        }

        private void SetBossVisible(bool visible)
        {
            _bossHealth.Rect.gameObject.SetActive(visible);
            _bossTitle.enabled = _bossText.enabled = visible;
        }

        // Every machine, from synced state only: phase (RunDirector), Guardian.IsWindingUp (windup RPC), local HP and
        // the local player's position.
        private void UpdateBossAndWarning()
        {
            bool bossVisible = _phase == RoundPhase.Round4Boss && _guardian && _guardian.IsSpawned &&
                _guardian.IsEngaged && _guardian.Health && !_bossFinished;
            bool inBossFight = bossVisible && _guardian.Health.IsAlive;
            SetBossVisible(bossVisible && _bossStarted && (inBossFight || Time.time < _bossDeathUntil));

            bool windup = inBossFight && _guardian.IsWindingUp;
            bool low = _lowHealth;
            _bossTint.enabled = windup;
            _warningBorder.enabled = low && warningVignette;
            if (_warningBorder.color != LowHealthTint) _warningBorder.color = LowHealthTint;
            ShowAlert(windup ? Alert.BossIncoming : low ? Alert.LowHealth : InTraderRoom() ? Alert.Upgrade : Alert.None);
        }

        // Kit "07 TRADER ROOM": after Round 3, the upgrade reminder stays up while this player is in the trader room.
        private bool InTraderRoom()
        {
            if (!_local || _phase is not (RoundPhase.Reunion or RoundPhase.Trader or RoundPhase.BossVestibule)) return false;
            foreach (var zone in ConfinerZone.All)
                if (zone && zone.ZoneId == TraderZone && zone.Contains(_local.transform.position)) return true;
            return false;
        }

        private const string TraderZone = "Room5";

        private void ShowAlert(Alert alert)
        {
            if (_alert == alert) return;
            _alert = alert;
            _alertTitle.enabled = _alertMessage.enabled = alert != Alert.None;
            var message = _alertMessage.rectTransform;
            switch (alert)
            {
                case Alert.BossIncoming:
                    _alertTitle.text = "ATTENTION!";
                    _alertMessage.text = "THE BOSS IS PREPARING TO\nSTRIKE\u2014BE CAREFUL!";
                    _alertMessage.color = AlertOrange;
                    message.anchoredPosition = new Vector2(0, -109);
                    break;
                case Alert.LowHealth:
                    _alertTitle.text = "WARNING!";
                    _alertMessage.text = _potionBinding.Length > 0
                        ? $"HEALTH BELOW 10%  /  PRESS {_potionBinding} TO HEAL" : "HEALTH BELOW 10%";
                    _alertMessage.color = AlertRed;
                    message.anchoredPosition = new Vector2(0, -95.5f);
                    break;
                case Alert.Upgrade:
                    _alertTitle.text = "ATTENTION!";
                    _alertMessage.text = "QUICKLY UPGRADE YOUR WEAPONS TO\nPREPARE FOR THE FINAL ASSAULT";
                    _alertMessage.color = AlertOrange;
                    message.anchoredPosition = new Vector2(0, -109);
                    break;
            }
        }
    }
}
