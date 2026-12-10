using System.Collections.Generic;
using LastDescent.Core;
using LastDescent.FX;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace LastDescent.Traps
{
    /// <summary>
    /// Bụi gai sống — a living bramble. Lurks with half-shut glowing eyes; when enemies wade in it wakes,
    /// hooks them with vine arms (vines coil up their legs), slows them and scratches them over time.
    /// Stats: Damage per tick, Cooldown = tick interval, SlowFactor, Duration = how long the slow lingers.
    /// </summary>
    public class BrambleTrap : ContactTrap
    {
        [SerializeField] private SpriteRenderer _sprite;
        [SerializeField] private Sprite _idleSprite;
        [Tooltip("Waking up and reaching out: angry face → arms fully open.")]
        [SerializeField] private Sprite[] _openFrames;
        [Tooltip("Looped while holding something.")]
        [SerializeField] private Sprite[] _holdFrames;
        [Tooltip("Vines coiling up a victim's legs, low → high.")]
        [SerializeField] private Sprite[] _wrapFrames;
        [SerializeField, Min(0.01f)] private float _openTime = 0.3f;
        [SerializeField, Min(0f)] private float _holdFps = 3f;
        [SerializeField, Min(0.01f)] private float _wrapGrowTime = 0.35f;
        [Tooltip("Eye glow; pulses softly and flares while holding.")]
        [SerializeField] private Light2D _eyeGlow;
        [SerializeField, Min(1f)] private float _angryGlow = 2.2f;
        [SerializeField, Min(0f)] private float _pulseSpeed = 1.2f;
        [SerializeField, Range(0f, 0.6f)] private float _pulseAmount = 0.15f;
        [Tooltip("Seconds it stays awake after the last victim leaves.")]
        [SerializeField, Min(0f)] private float _calmDelay = 0.35f;

        private sealed class Wrap { public SpriteRenderer Renderer; public float Since; public float ReleasedAt = -1f; }

        private readonly NetworkVariable<bool> _holding = new();
        private readonly Dictionary<ulong, Wrap> _wraps = new();
        private readonly List<ulong> _drop = new();
        private float _open;
        private float _calmAt;
        private float _glowBoost = 1f;
        private float _glowBase;

        protected override void Awake()
        {
            base.Awake();
            if (_eyeGlow) _glowBase = _eyeGlow.intensity;
        }

        /// <inheritdoc/>
        protected override void ServerTick(float dt)
        {
            var s = Stats;
            foreach (var h in Occupants)
            {
                var status = h.GetComponent<StatusEffects>();
                if (status) status.ApplySlow(s.SlowFactor, Mathf.Max(0.1f, s.Duration));
                TryHit(h, s.Damage, s.Cooldown);
            }
            if (Occupants.Count > 0) _calmAt = Time.time + _calmDelay;
            bool holding = Time.time < _calmAt;
            if (_holding.Value != holding) _holding.Value = holding;
        }

        /// <inheritdoc/>
        protected override void OnEnemyEntered(Health enemy) => GrabRpc(enemy.NetworkObject);

        /// <inheritdoc/>
        protected override void OnEnemyExited(Health enemy)
        {
            if (enemy && enemy.IsSpawned) ReleaseRpc(enemy.NetworkObjectId);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void GrabRpc(NetworkObjectReference victim)
        {
            if (!victim.TryGet(out var no)) return;
            FXEvents.PixelFx(PixelFxId.Thorns, transform.position, no.transform.position - transform.position, 0.6f);
            if (_wrapFrames == null || _wrapFrames.Length == 0) return;
            if (_wraps.TryGetValue(no.NetworkObjectId, out var existing) && existing.Renderer)
            {
                existing.ReleasedAt = -1f;
                return;
            }
            var go = new GameObject("VineWrap");
            go.transform.SetParent(no.transform, false);
            go.transform.localPosition = new Vector3(0f, 0.28f, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = Layers.SortObjects;
            sr.sortingOrder = 5; // above the victim's body inside its sorting group
            sr.sprite = _wrapFrames[0];
            _wraps[no.NetworkObjectId] = new Wrap { Renderer = sr, Since = Time.time };
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ReleaseRpc(ulong victimId)
        {
            if (_wraps.TryGetValue(victimId, out var w)) w.ReleasedAt = Time.time;
        }

        private void Update()
        {
            bool holding = IsSpawned && _holding.Value;
            // arms open quickly when something is caught and draw back a little slower
            _open = Mathf.MoveTowards(_open, holding ? 1f : 0f, Time.deltaTime / (holding ? _openTime : _openTime * 1.6f));
            if (_sprite) _sprite.sprite = PickFrame(holding);
            if (_eyeGlow)
            {
                _glowBoost = Mathf.MoveTowards(_glowBoost, holding ? _angryGlow : 1f, Time.deltaTime * 6f);
                float pulse = 1f + _pulseAmount * Mathf.Sin(Time.time * _pulseSpeed * Mathf.PI * 2f);
                _eyeGlow.intensity = _glowBase * _glowBoost * pulse;
            }
            UpdateWraps();
        }

        private Sprite PickFrame(bool holding)
        {
            bool hasOpen = _openFrames != null && _openFrames.Length > 0;
            if (_open <= 0.001f || !hasOpen) return _idleSprite ? _idleSprite : _sprite.sprite;
            if (_open >= 0.999f && holding && _holdFrames != null && _holdFrames.Length > 0)
                return _holdFrames[Mathf.FloorToInt(Time.time * _holdFps) % _holdFrames.Length];
            int i = Mathf.Clamp(Mathf.CeilToInt(_open * _openFrames.Length) - 1, 0, _openFrames.Length - 1);
            return _openFrames[i];
        }

        private void UpdateWraps()
        {
            if (_wraps.Count == 0) return;
            _drop.Clear();
            int last = _wrapFrames.Length - 1;
            foreach (var kv in _wraps)
            {
                var w = kv.Value;
                if (!w.Renderer) { _drop.Add(kv.Key); continue; }
                float grow = Mathf.Clamp01((Time.time - w.Since) / _wrapGrowTime);
                if (w.ReleasedAt >= 0f)
                {
                    // vines slide back down once the victim pulls free
                    float away = Time.time - w.ReleasedAt;
                    if (away > 0.25f) { Destroy(w.Renderer.gameObject); _drop.Add(kv.Key); continue; }
                    grow *= 1f - away / 0.25f;
                }
                w.Renderer.sprite = _wrapFrames[Mathf.Clamp(Mathf.CeilToInt(grow * _wrapFrames.Length) - 1, 0, last)];
            }
            foreach (var id in _drop) _wraps.Remove(id);
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            foreach (var w in _wraps.Values) if (w.Renderer) Destroy(w.Renderer.gameObject);
            _wraps.Clear();
            base.OnNetworkDespawn();
        }
    }
}
