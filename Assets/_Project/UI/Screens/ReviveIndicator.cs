using System.Collections.Generic;
using LastDescent.Core;
using LastDescent.Flow;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LastDescent.UI
{
    /// <summary>
    /// Boss-room revive countdown, shown on every machine: "REVIVE 3.2s" and a small progress bar above the downed
    /// player's head while a partner stands within <see cref="FlowTuning.ReviveRadius"/>. The local human player who
    /// is reviving also gets a "CANCEL (Q)" button under the bar; the button or the Q key calls
    /// <see cref="SurvivalSystem.RequestCancelRevive"/> (the revive then stays off until they step out of range and
    /// back in). Driven only by <see cref="SurvivalSystem.ClientReviveStatus"/>; it never changes game state itself.
    /// Built from code the first time a revive starts, as a plain object in the active scene, so it is destroyed with
    /// the scene on unload. Text is ASCII on purpose (the pixel font has no Vietnamese glyphs).
    /// </summary>
    public sealed class ReviveIndicator : MonoBehaviour
    {
        private const float StaleSeconds = 0.6f;   // no update for this long (lost/ended): hide
        private const float HeadPadding = 0.35f;   // world units above the head
        private const float BarWidth = 150f, BarHeight = 12f;

        private static readonly Color Track = new(0.04f, 0.04f, 0.08f, 0.9f);
        private static readonly Color Fill = new Color32(92, 225, 230, 255); // HUD cyan
        private static readonly Color TextColor = new Color32(255, 189, 89, 255); // HUD gold

        private static ReviveIndicator _instance;

        private readonly Dictionary<GameObject, Entry> _entries = new();
        private readonly List<GameObject> _stale = new();
        private RectTransform _root;
        private PixelButton _cancel;
        private float _nextCancelAllowed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            _instance = null;
            SurvivalSystem.ClientReviveStatus -= OnStatus;
            SurvivalSystem.ClientReviveStatus += OnStatus;
        }

        private static void OnStatus(ReviveStatus status)
        {
            if (!status.Downed) return;
            if (!_instance)
            {
                if (!status.IsRunning) return;
                _instance = new GameObject(nameof(ReviveIndicator)).AddComponent<ReviveIndicator>();
            }
            _instance.Apply(status);
        }

        private void Awake()
        {
            UiKit.AddCanvas(gameObject, 12); // just above the HUD (10) and voice icons (11), below the menus (90+)
            UiKit.EnsureEventSystem(transform);
            _root = (RectTransform)transform;
            _cancel = PixelButton.Create(transform, "Cancel Revive", "CANCEL (Q)", PixelButton.Variant.Secondary,
                UiKit.PixelFont, new Vector2(190f, 40f), 12f);
            var r = (RectTransform)_cancel.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            _cancel.onClick.AddListener(Cancel);
            _cancel.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private void Apply(ReviveStatus status)
        {
            if (!_entries.TryGetValue(status.Downed, out var entry))
            {
                if (!status.IsRunning) return;
                entry = new Entry(_root);
                _entries.Add(status.Downed, entry);
            }
            entry.Running = status.IsRunning;
            entry.Reviver = status.Reviver;
            entry.Progress = Mathf.Clamp01(status.Progress);
            entry.SecondsLeft = status.SecondsLeft;
            entry.LastUpdate = Time.unscaledTime;
            if (!entry.Running) entry.Hide();
        }

        private void Update()
        {
            var cam = Camera.main;
            Entry local = null;
            Vector2 localPos = default;

            foreach (var pair in _entries)
            {
                var downed = pair.Key;
                var entry = pair.Value;
                if (!downed) { _stale.Add(downed); entry.Destroy(); continue; }
                if (!entry.Running || !entry.Reviver || Time.unscaledTime - entry.LastUpdate > StaleSeconds || !cam)
                {
                    entry.Hide();
                    continue;
                }

                // Count down smoothly between the ~10 Hz server updates.
                float seconds = Mathf.Max(0f, entry.SecondsLeft - (Time.unscaledTime - entry.LastUpdate));
                Vector3 screen = cam.WorldToScreenPoint(HeadOf(downed));
                if (screen.z < 0f ||
                    !RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, null, out var pos))
                {
                    entry.Hide();
                    continue;
                }
                entry.Show(pos, entry.Progress, seconds);
                if (local == null && IsLocalHuman(entry.Reviver)) { local = entry; localPos = pos; }
            }
            foreach (var gone in _stale) _entries.Remove(gone);
            _stale.Clear();

            bool showCancel = local != null;
            if (_cancel.gameObject.activeSelf != showCancel) _cancel.gameObject.SetActive(showCancel);
            if (!showCancel) return;
            ((RectTransform)_cancel.transform).anchoredPosition = localPos + new Vector2(0f, -42f);
            var kb = Keyboard.current;
            if (kb != null && kb.qKey.wasPressedThisFrame) Cancel();
        }

        private void Cancel()
        {
            if (Time.unscaledTime < _nextCancelAllowed) return;
            _nextCancelAllowed = Time.unscaledTime + 0.25f;
            SurvivalSystem.RequestCancelRevive();
        }

        private static Vector3 HeadOf(GameObject player)
        {
            var body = player.GetComponent<Collider2D>();
            float top = body && body.enabled ? body.bounds.max.y : player.transform.position.y + 1f;
            return new Vector3(player.transform.position.x, top + HeadPadding, player.transform.position.z);
        }

        private static bool IsLocalHuman(GameObject player)
        {
            if (!player || !player.TryGetComponent<NetworkObject>(out var no) || !no.IsOwner) return false;
            return player.TryGetComponent<IPlayerAvatar>(out var avatar) && !avatar.IsBot;
        }

        /// <summary>Label and bar over one downed player.</summary>
        private sealed class Entry
        {
            private readonly RectTransform _group, _fill;
            private readonly TextMeshProUGUI _label;
            private string _shown;

            internal bool Running;
            internal GameObject Reviver;
            internal float Progress, SecondsLeft, LastUpdate;

            internal Entry(RectTransform parent)
            {
                _group = Rect("Revive", parent, new Vector2(220f, 46f));
                _label = new GameObject("Countdown", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
                var lr = _label.rectTransform;
                lr.SetParent(_group, false);
                lr.anchorMin = lr.anchorMax = lr.pivot = new Vector2(0.5f, 0.5f);
                lr.sizeDelta = new Vector2(220f, 22f);
                lr.anchoredPosition = new Vector2(0f, 12f);
                if (UiKit.PixelFont) _label.font = UiKit.PixelFont;
                _label.fontSize = 14f;
                _label.color = TextColor;
                _label.alignment = TextAlignmentOptions.Center;
                _label.textWrappingMode = TextWrappingModes.NoWrap;
                _label.raycastTarget = false;
                ScaledText.Attach(_label);

                var track = Rect("Bar", _group, new Vector2(BarWidth, BarHeight));
                track.anchoredPosition = new Vector2(0f, -10f);
                Paint(track, Track);
                _fill = Rect("Fill", track, Vector2.zero);
                _fill.anchorMin = Vector2.zero;
                _fill.anchorMax = new Vector2(0f, 1f);
                _fill.pivot = new Vector2(0f, 0.5f);
                _fill.offsetMin = new Vector2(2f, 2f);
                _fill.offsetMax = new Vector2(-2f, -2f);
                Paint(_fill, Fill);
                _group.gameObject.SetActive(false);
            }

            internal void Show(Vector2 position, float progress, float seconds)
            {
                if (!_group.gameObject.activeSelf) _group.gameObject.SetActive(true);
                _group.anchoredPosition = position;
                _fill.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
                string text = $"REVIVE {seconds:0.0}s";
                if (text != _shown) { _shown = text; _label.text = text; }
            }

            internal void Hide()
            {
                if (_group && _group.gameObject.activeSelf) _group.gameObject.SetActive(false);
            }

            internal void Destroy()
            {
                if (_group) Object.Destroy(_group.gameObject);
            }

            private static RectTransform Rect(string name, Transform parent, Vector2 size)
            {
                var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
                r.SetParent(parent, false);
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
                r.sizeDelta = size;
                return r;
            }

            private static void Paint(RectTransform r, Color color)
            {
                var image = r.gameObject.AddComponent<Image>();
                image.color = color;
                image.raycastTarget = false;
            }
        }
    }
}
