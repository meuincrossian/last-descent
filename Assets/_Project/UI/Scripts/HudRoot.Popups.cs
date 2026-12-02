using System.Collections.Generic;
using LastDescent.Boss;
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
        private readonly Queue<int> _pendingShards = new();
        private Image _warningBorder;
        private RectTransform _warningPanel, _traderPanel;
        private TextMeshProUGUI _warningTitle;
        private readonly Meter[] _armorSegments = new Meter[4];
        private Tween _roundTween, _roleTween, _shardFlight;
        private bool _bossStarted, _bossFinished, _visibleTelegraph;
        private int _activePylons = -1;
        private float _armorFraction, _nextTelegraphCheck, _traderUntil, _bossDeathUntil;
        private CanvasGroup _round, _role, _shardPopup;
        private TextMeshProUGUI _roundLabel, _roundDifficulty, _roleLabel, _roleDetail, _bossText;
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

            _bossHealth = new Meter(_dynamic, "Boss Health", Top, 0, -69, 510, 14, Red);
            float segmentWidth = 510f / _armorSegments.Length;
            for (int i = 0; i < _armorSegments.Length; i++)
            {
                float x = (i + .5f) * segmentWidth - 255;
                _armorSegments[i] = new Meter(_bossHealth.Rect, $"Armor {i + 1}", Center,
                    x, 0, segmentWidth - 3, 6, new Color(.75f, .88f, 1));
                _armorSegments[i].Rect.GetComponent<Image>().color = new Color(.05f, .10f, .16f, .75f);
            }
            _bossText = Text(_dynamic, "Boss Value", Top, 0, -52, 550, 18, 11);

            _warningPanel = PopupPanel("Warning", -137, 74);
            _warningTitle = Text(_warningPanel, "Title", Center, 0, 21, 850, 24, 18);
            _warning = Text(_warningPanel, "Message", Center, 0, -12, 860, 42, 15);
            _traderPanel = PopupPanel("Trader Warning", -137, 74);
            Text(_traderPanel, "Title", Center, 0, 21, 850, 24, 18).text = "ATTENTION!";
            Text(_traderPanel, "Message", Center, 0, -12, 860, 42, 15).text =
                "QUICKLY UPGRADE YOUR WEAPONS TO PREPARE FOR THE FINAL ASSAULT";
            _notice = Text(_popups, "Notification", Top, 0, -308, 870, 70, 13);
            _notice.color = Gold;

            _round = Group(PopupPanel("Round Banner", -229, 66).GetComponent<Image>());
            _roundLabel = Text(_round.transform, "Round", Center, 0, 13, 850, 24, 15);
            _roundLabel.color = Gold;
            _roundDifficulty = Text(_round.transform, "Difficulty", Center, 0, -13, 850, 22, 13);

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

        private RectTransform PopupPanel(string name, float y, float height)
        {
            var image = Panel(_popups, name, Top, 0, y, 900, height);
            image.color = new Color(0, 0, 0, .6f);
            return image.rectTransform;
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
            _traderUntil = 0;
            _warningBorder.enabled = false;
            _warningPanel.gameObject.SetActive(false);
            _traderPanel.gameObject.SetActive(false);
            SetBossVisible(false);
            _pendingShards.Clear();
            _animatedShard = -1;
            _round.gameObject.SetActive(false);
            _role.gameObject.SetActive(false);
            _shardPopup.gameObject.SetActive(false);
            _shardShade.enabled = false;
            _menu.gameObject.SetActive(false);
            _noticeUntil = 0;
            _notice.text = _warning.text = "";
        }

        private void ShowBanner(string message)
        {
            HudPlayerRow.Stop(ref _roundTween);
            int lineBreak = message.IndexOf('\n');
            _roundLabel.text = message.Substring(0, lineBreak);
            _roundDifficulty.text = message.Substring(lineBreak + 1);
            _round.alpha = 0;
            var rect = (RectTransform)_round.transform;
            rect.anchoredPosition = new Vector2(0, -195);
            _round.gameObject.SetActive(true);
            _roundTween = Tween.Custom(0f, 3.15f, 3.15f, age =>
            {
                _round.alpha = Fade(age, .3f, 2.8f, .35f);
                rect.anchoredPosition = new Vector2(0, Mathf.Lerp(-195, -229, Mathf.Clamp01(age / .3f)));
                if (age >= 3.15f) _round.gameObject.SetActive(false);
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
            _bagImage.enabled = visible && shardBag;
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
                GameEvents.BossArmorChanged += ArmorChanged;
            }
            else
            {
                BossEncounter.Started -= BossStarted;
                BossEncounter.DeathStarted -= BossDeathStarted;
                BossEncounter.Defeated -= BossDefeated;
                GameEvents.BossArmorChanged -= ArmorChanged;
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
            _guardian = guardian;
            if (!_guardian) return;
            _armorFraction = _guardian.ArmorFraction;
            if (_guardian.IsServer) _activePylons = _guardian.ActivePylonCount;
            RefreshArmor();
            if (!_guardian.Health) return;
            _guardian.Health.Changed += BossHealthChanged;
            BossHealthChanged(_guardian.Health.Current, _guardian.Health.Max);
        }

        private void BossHealthChanged(float current, float max)
        {
            _bossHealth.Set(max > 0 ? current / max : 0);
            _bossText.text = $"BOSS HEALTH  {current:0}/{max:0}";
        }

        private void ArmorChanged(float fraction, int pylons)
        {
            _armorFraction = fraction;
            _activePylons = pylons;
            RefreshArmor();
        }

        private void RefreshArmor()
        {
            for (int i = 0; i < _armorSegments.Length; i++)
                _armorSegments[i].Set(_activePylons >= 0 && i >= _activePylons ? 0 :
                    _armorFraction * _armorSegments.Length - i);
        }

        private void SetBossVisible(bool visible)
        {
            _bossHealth.Rect.gameObject.SetActive(visible);
            _bossText.enabled = visible;
        }

        private void UpdateBossAndWarning()
        {
            bool bossVisible = _phase == RoundPhase.Round4Boss && _guardian && _guardian.IsSpawned &&
                _guardian.IsEngaged && _guardian.Health && !_bossFinished;
            bool inBossFight = bossVisible && _guardian.Health.IsAlive;
            SetBossVisible(bossVisible && _bossStarted && (inBossFight || Time.time < _bossDeathUntil));

            if (!inBossFight) _visibleTelegraph = false;
            else if (!_guardian.IsServer && Time.unscaledTime >= _nextTelegraphCheck)
            {
                _nextTelegraphCheck = Time.unscaledTime + .075f;
                _visibleTelegraph = FindAnyObjectByType<Telegraph>();
            }

            bool windup = inBossFight && (_guardian.IsServer ? _guardian.AttackState == AttackState.Windup : _visibleTelegraph);
            bool low = _lowHealth;
            _warningPanel.gameObject.SetActive(windup || low);
            bool showTrader = !windup && !low && Time.unscaledTime < _traderUntil;
            _traderPanel.gameObject.SetActive(showTrader);
            _warningBorder.enabled = (windup || low) && warningVignette;
            if (!windup && !low) return;

            string text = windup ? "THE BOSS IS PREPARING TO STRIKE \u2014 BE CAREFUL" :
                _potionBinding.Length > 0 ? $"YOUR HEALTH IS BELOW 10% \u2014 PRESS [{_potionBinding}] TO USE A RECOVERY POTION QUICKLY!" :
                    "YOUR HEALTH IS BELOW 10%";
            _warningTitle.text = windup ? "ATTENTION!" : "WARNING!";
            if (_warning.text != text) _warning.text = text;
            var color = windup ? new Color(.64f, .27f, .91f, .35f) : new Color(.56f, .04f, .08f, .3f);
            if (_warningBorder.color != color) _warningBorder.color = color;
        }
    }
}
