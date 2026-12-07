using System.Collections;
using System.Collections.Generic;
using LastDescent.Audio;
using LastDescent.Core;
using PrimeTween;
using UnityEngine;

namespace LastDescent.FX
{
    /// <summary>
    /// Game feel for anything with a Core <see cref="Health"/>: white flash, squash, hit sparks (particles + pixelfx),
    /// damage numbers, hit sound, a small camera kick, hit-stop, death puff + shake on death, heal sparkles.
    /// Runs on every machine from Health's client events (cosmetic only). Knockback is done by Health.
    /// The flash briefly swaps each SpriteRenderer to an unlit flash material (works with
    /// Sprite-Lit materials: the original material is restored afterwards).
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class HitFeedback : MonoBehaviour
    {
        private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");
        private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");

        [Tooltip("Transform to squash (the sprite root). Defaults to the first SpriteRenderer's transform.")]
        [SerializeField] private Transform _visual;
        [Tooltip("Optional; falls back to the FXCatalog flash material.")]
        [SerializeField] private Material _flashMaterial;
        [SerializeField] private Color _flashColor = Color.white;
        [SerializeField, Min(0f)] private float _flashSeconds = 0.08f;
        [SerializeField] private Vector3 _squash = new(0.25f, -0.2f, 0f);
        [SerializeField, Min(0f)] private float _squashSeconds = 0.18f;
        [SerializeField] private bool _showDamageNumbers = true;
        [SerializeField] private FXType _hitFx = FXType.HitSpark;
        [SerializeField] private FXType _deathFx = FXType.EnemyDeathPuff;
        [SerializeField, Range(0f, 1f)] private float _deathShake = 0.3f;
        [Tooltip("Camera kick for a normal hit (0..1, distance-attenuated).")]
        [SerializeField, Range(0f, 1f)] private float _hitShake = 0.12f;
        [Tooltip("Camera kick for a critical hit (0..1, distance-attenuated).")]
        [SerializeField, Range(0f, 1f)] private float _critShake = 0.35f;
        [SerializeField] private SoundId _hitSound = SoundId.Hit;

        private Health _health;
        private SpriteRenderer[] _renderers;
        private readonly Dictionary<SpriteRenderer, Material> _originals = new();
        private MaterialPropertyBlock _block;
        private Vector3 _visualBaseScale;
        private Tween _squashTween;
        private Coroutine _flash;
        private DamageInfo _lastHit;

        private void Awake()
        {
            _health = GetComponent<Health>();
            var all = GetComponentsInChildren<SpriteRenderer>(true);
            var list = new List<SpriteRenderer>();
            foreach (var r in all) if (!r.name.Contains("Shadow")) list.Add(r);
            _renderers = list.ToArray();
            if (!_visual && _renderers.Length > 0) _visual = _renderers[0].transform;
            if (_visual) _visualBaseScale = _visual.localScale;
            _block = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            _health.Damaged += OnDamaged;
            _health.Healed += OnHealed;
            _health.Died += OnDied;
        }

        private void OnDisable()
        {
            _health.Damaged -= OnDamaged;
            _health.Healed -= OnHealed;
            _health.Died -= OnDied;
            RestoreMaterials();
            _squashTween.Stop();
            if (_visual) _visual.localScale = _visualBaseScale;
        }

        private void OnDamaged(Health health, DamageInfo info)
        {
            _lastHit = info;
            Vector2 pos = transform.position;
            Flash();
            Squash();
            FXEvents.Spawn(_hitFx, pos - info.Direction * 0.2f, info.Direction, info.IsCritical ? 1.4f : 1f);
            FXEvents.PixelFx(info.IsCritical ? PixelFxId.CritHit : PixelFxId.HitSpark, pos, info.Direction);
            float shake = info.IsCritical ? _critShake : _hitShake;
            if (shake > 0f) GameEvents.RaiseShake(pos, shake);
            if (_showDamageNumbers)
            {
                var kind = info.IsCritical ? DamageNumberKind.Critical
                    : health.Team == Team.Player ? DamageNumberKind.PlayerHurt : DamageNumberKind.Normal;
                FXEvents.DamageNumber(pos, info.Amount, kind);
            }
            SoundEvents.Play(_hitSound, pos);
            // Died fires from the HP NetworkVariable; kills report their own hit-stop in OnDied.
            if (health.IsAlive) HitStopDirector.Report(health, info, false);
        }

        private void OnHealed(Health health, float amount)
        {
            if (_showDamageNumbers) FXEvents.DamageNumber(transform.position, amount, DamageNumberKind.Heal);
            FXEvents.PixelFx(PixelFxId.Heal, transform.position, default, 1f, transform);
        }

        private void OnDied(Health health)
        {
            Vector2 pos = transform.position;
            FXEvents.Spawn(_deathFx, pos);
            string custom = GetComponentInParent<IDeathFxSource>()?.DeathFxId;
            FXEvents.PixelFx(!string.IsNullOrEmpty(custom) ? custom
                : health.Team == Team.Player ? PixelFxId.DissolveBurn : PixelFxId.Poof, pos);
            if (_deathShake > 0f) GameEvents.RaiseShake(pos, _deathShake);
            HitStopDirector.Report(health, _lastHit, true);
        }

        private void Flash()
        {
            if (_flashSeconds <= 0f) return;
            var mat = _flashMaterial ? _flashMaterial
                : FXSpawner.Instance && FXSpawner.Instance.Catalog ? FXSpawner.Instance.Catalog.FlashMaterial : null;
            if (!mat) return;
            if (_flash != null) StopCoroutine(_flash);
            _flash = StartCoroutine(FlashRoutine(mat));
        }

        private IEnumerator FlashRoutine(Material mat)
        {
            foreach (var r in _renderers)
            {
                if (!r) continue;
                if (!_originals.ContainsKey(r)) _originals[r] = r.sharedMaterial;
                r.sharedMaterial = mat;
                r.GetPropertyBlock(_block);
                _block.SetColor(FlashColorId, _flashColor);
                _block.SetFloat(FlashAmountId, PlayerOptions.FlashStrength);
                r.SetPropertyBlock(_block);
            }
            yield return new WaitForSecondsRealtime(_flashSeconds);
            RestoreMaterials();
            _flash = null;
        }

        private void RestoreMaterials()
        {
            foreach (var kv in _originals) if (kv.Key) kv.Key.sharedMaterial = kv.Value;
            _originals.Clear();
        }

        private void Squash()
        {
            if (!_visual || _squashSeconds <= 0f) return;
            _squashTween.Stop();
            _visual.localScale = _visualBaseScale;
            _squashTween = Tween.PunchScale(_visual, _squash, _squashSeconds, frequency: 8f, useUnscaledTime: true);
        }
    }
}
