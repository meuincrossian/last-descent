using System;
using System.Collections.Generic;
using UnityEngine;

namespace AncientDungeon.Traps
{
    /// <summary>
    /// Hit points plus the status effects traps can apply: slow (bramble) and root (bear trap).
    /// Anything a trap can hurt needs one of these.
    /// </summary>
    public class Health : MonoBehaviour
    {
        public static readonly List<Health> All = new();

        public float maxHp = 40f;
        public float Hp { get; private set; }
        public bool IsDead => Hp <= 0f;
        public float Fraction => maxHp > 0f ? Hp / maxHp : 0f;

        public event Action<Health, float> Damaged;
        public event Action<Health> Died;

        float _slowUntil, _slowFactor = 1f, _rootUntil, _flashUntil;
        SpriteRenderer[] _renderers;
        Color[] _baseColors;

        public bool IsRooted => Time.time < _rootUntil;
        public bool IsSlowed => Time.time < _slowUntil;

        /// <summary>0 while rooted, the slow factor while slowed, otherwise 1.</summary>
        public float SpeedMultiplier => IsRooted ? 0f : IsSlowed ? _slowFactor : 1f;

        void Awake()
        {
            Hp = maxHp;
            CacheRenderers();
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        /// <summary>Collects the sprites that get hit/slow tints (everything except the health bar).</summary>
        public void CacheRenderers()
        {
            var list = new List<SpriteRenderer>();
            foreach (var r in GetComponentsInChildren<SpriteRenderer>(true))
            {
                bool inBar = false;
                for (var t = r.transform; t && t != transform; t = t.parent) if (t.name == "HpBar") { inBar = true; break; }
                if (!inBar) list.Add(r);
            }
            _renderers = list.ToArray();
            _baseColors = new Color[_renderers.Length];
            for (int i = 0; i < _renderers.Length; i++) _baseColors[i] = _renderers[i].color;
        }

        public void ResetHealth(float hp)
        {
            maxHp = hp;
            Hp = hp;
        }

        public void TakeDamage(float amount)
        {
            if (IsDead || amount <= 0f) return;
            Hp = Mathf.Max(0f, Hp - amount);
            _flashUntil = Time.time + 0.12f;
            Damaged?.Invoke(this, amount);
            if (IsDead) Died?.Invoke(this);
        }

        /// <summary>Slows movement to <paramref name="factor"/> (0.5 = half speed) for a while; the strongest slow wins.</summary>
        public void ApplySlow(float factor, float duration)
        {
            _slowFactor = IsSlowed ? Mathf.Min(_slowFactor, factor) : factor;
            _slowUntil = Mathf.Max(_slowUntil, Time.time + duration);
        }

        public void Root(float duration) => _rootUntil = Mathf.Max(_rootUntil, Time.time + duration);

        void LateUpdate()
        {
            if (_renderers == null) return;
            Color tint = Color.white;
            if (Time.time < _flashUntil) tint = new Color(1f, 0.35f, 0.35f);
            else if (IsRooted) tint = new Color(0.75f, 0.75f, 0.8f);
            else if (IsSlowed) tint = new Color(0.75f, 0.95f, 0.7f);
            for (int i = 0; i < _renderers.Length; i++)
                if (_renderers[i]) _renderers[i].color = _baseColors[i] * tint;
        }
    }
}
