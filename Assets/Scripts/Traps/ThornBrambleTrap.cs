using System.Collections.Generic;
using UnityEngine;

namespace AncientDungeon.Traps
{
    /// <summary>
    /// A living bramble. When an enemy wades in, it wakes up, throws its vine arms open and hooks them
    /// round the victim, while thorny vines coil up the victim's legs. Victims are slowed and scratched.
    /// When nothing is caught the arms draw back in and it goes back to lurking.
    /// </summary>
    public class ThornBrambleTrap : TrapBase
    {
        public SpriteRenderer spriteRenderer;
        public Sprite idleSprite;
        [Tooltip("Waking up and reaching out: angry face -> arms fully open.")]
        public Sprite[] openFrames;
        [Tooltip("Looped while holding something: hooked arms squeezing.")]
        public Sprite[] holdFrames;
        [Tooltip("Vines coiling up a victim's legs, from low to high. Parented to the victim while it is caught.")]
        public Sprite[] wrapFrames;
        public float openTime = 0.3f;
        public float holdFps = 3f;
        public float wrapGrowTime = 0.35f;
        [Tooltip("Optional glow from the eyes; flares up while it holds something.")]
        public FlickerLight2D eyeGlow;
        public float angryGlow = 2.2f;
        public float slowFactor = 0.45f;
        public float damagePerTick = 2f;
        public float tickInterval = 1f;

        class Wrap { public SpriteRenderer sr; public float since, lastSeen; }

        readonly List<Health> _hits = new();
        readonly Dictionary<Health, Wrap> _wraps = new();
        readonly List<Health> _drop = new();
        float _open, _angryUntil;

        void Start()
        {
            if (idleSprite) spriteRenderer.sprite = idleSprite;
        }

        void Update()
        {
            OverlapBox(transform.position, new Vector2(0.95f, 0.95f), _hits);
            foreach (var h in _hits)
            {
                h.ApplySlow(slowFactor, 0.4f);
                Hit(h, damagePerTick, tickInterval);
                Grab(h);
            }
            if (_hits.Count > 0) _angryUntil = Time.time + 0.35f;
            bool holding = Time.time < _angryUntil;

            // arms open quickly when something is caught, draw back a little slower when it is gone
            _open = Mathf.MoveTowards(_open, holding ? 1f : 0f, Time.deltaTime / (holding ? openTime : openTime * 1.6f));
            spriteRenderer.sprite = PickFrame(holding);

            if (eyeGlow) eyeGlow.boost = Mathf.MoveTowards(eyeGlow.boost, holding ? angryGlow : 1f, Time.deltaTime * 6f);
            UpdateWraps();
        }

        Sprite PickFrame(bool holding)
        {
            bool hasOpen = openFrames != null && openFrames.Length > 0;
            if (_open <= 0.001f || !hasOpen) return idleSprite ? idleSprite : spriteRenderer.sprite;
            if (_open >= 0.999f && holding && holdFrames != null && holdFrames.Length > 0)
                return holdFrames[Mathf.FloorToInt(Time.time * holdFps) % holdFrames.Length];
            int i = Mathf.Clamp(Mathf.CeilToInt(_open * openFrames.Length) - 1, 0, openFrames.Length - 1);
            return openFrames[i];
        }

        void Grab(Health h)
        {
            if (wrapFrames == null || wrapFrames.Length == 0) return;
            if (!_wraps.TryGetValue(h, out var w) || !w.sr)
            {
                var go = new GameObject("VineWrap");
                go.transform.SetParent(h.transform, false);
                go.transform.localPosition = new Vector3(0f, 0.28f, 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingLayerName = spriteRenderer.sortingLayerName == MapLayers.SortFloor ? MapLayers.SortObjects : spriteRenderer.sortingLayerName;
                sr.sortingOrder = 5;                       // above the victim's body inside its sorting group
                sr.sprite = wrapFrames[0];
                w = new Wrap { sr = sr, since = Time.time };
                _wraps[h] = w;
            }
            w.lastSeen = Time.time;
        }

        void UpdateWraps()
        {
            _drop.Clear();
            foreach (var kv in _wraps)
            {
                var w = kv.Value;
                if (!kv.Key || kv.Key.IsDead || !w.sr) { _drop.Add(kv.Key); continue; }
                float away = Time.time - w.lastSeen;
                float grow = Mathf.Clamp01((Time.time - w.since) / wrapGrowTime);
                // vines slide back down once the victim has pulled free
                if (away > 0.1f) grow = Mathf.Clamp01(1f - away / 0.25f) * grow;
                if (away > 0.35f) { Destroy(w.sr.gameObject); _drop.Add(kv.Key); continue; }
                w.sr.sprite = wrapFrames[Mathf.Clamp(Mathf.CeilToInt(grow * wrapFrames.Length) - 1, 0, wrapFrames.Length - 1)];
            }
            foreach (var h in _drop) _wraps.Remove(h);
        }

        void OnDestroy()
        {
            foreach (var w in _wraps.Values) if (w.sr) Destroy(w.sr.gameObject);
        }
    }
}
