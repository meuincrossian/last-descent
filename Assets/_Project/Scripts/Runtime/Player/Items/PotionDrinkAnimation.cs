using LastDescent.FX;
using PrimeTween;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>
    /// Local drink feedback for <see cref="PotionSlot.Drank"/> (every machine): a bottle pops up beside the head and
    /// tips toward the mouth, the body flashes green, and a "+HP" number floats up. Purely cosmetic.
    /// </summary>
    [RequireComponent(typeof(PotionSlot))]
    public class PotionDrinkAnimation : MonoBehaviour
    {
        [SerializeField] private Sprite _bottle;
        [Tooltip("Unlit sprite material so the bottle reads in dark rooms (falls back to the default).")]
        [SerializeField] private Material _unlitMaterial;
        [SerializeField] private Color _flash = new(0.45f, 1f, 0.55f, 1f);
        [SerializeField, Min(0.1f)] private float _seconds = 0.7f;
        [SerializeField] private Vector2 _bottleOffset = new(0.35f, 1.05f);
        [SerializeField, Min(0.1f)] private float _bottleSize = 0.55f;

        private PotionSlot _slot;
        private SpriteRenderer[] _body;
        private Color[] _baseColors;
        private Tween _flashTween;

        private void Awake() => _slot = GetComponent<PotionSlot>();
        private void OnEnable() { if (_slot) _slot.Drank += Play; }
        private void OnDisable()
        {
            if (_slot) _slot.Drank -= Play;
            if (_flashTween.isAlive) { _flashTween.Stop(); RestoreColors(); }
        }

        private void Play(float amount)
        {
            FXEvents.DamageNumber((Vector2)transform.position + Vector2.up * 1.3f, amount, DamageNumberKind.Heal);
            SpawnBottle();
            Flash();
        }

        private void SpawnBottle()
        {
            if (!_bottle) return;
            var go = new GameObject("PotionBottle");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = _bottleOffset;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _bottle;
            if (_unlitMaterial) sr.sharedMaterial = _unlitMaterial;
            sr.sortingLayerName = "Objects";
            sr.sortingOrder = 300;
            float size = Mathf.Max(_bottle.bounds.size.x, _bottle.bounds.size.y);
            float scale = size > 0f ? _bottleSize / size : 1f;
            var t = go.transform;
            float tip = _seconds * 0.55f, fade = _seconds - tip;
            Tween.Custom(0f, 1f, tip, v =>
            {
                if (!t) return;
                t.localScale = Vector3.one * scale * Mathf.Lerp(0.4f, 1f, Mathf.Min(1f, v * 2f));
                t.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(0f, 115f, v)); // tips toward the face
            }, Ease.OutQuad);
            Tween.Custom(1f, 0f, fade, a =>
            {
                if (!sr) return;
                var c = sr.color; c.a = a; sr.color = c;
                t.localPosition = _bottleOffset + Vector2.up * (1f - a) * 0.3f;
            }, startDelay: tip).OnComplete(() => { if (go) Destroy(go); }, warnIfTargetDestroyed: false);
        }

        private void Flash()
        {
            if (_flashTween.isAlive) { _flashTween.Stop(); RestoreColors(); }
            _body = GetComponentsInChildren<SpriteRenderer>();
            _baseColors = new Color[_body.Length];
            for (int i = 0; i < _body.Length; i++) _baseColors[i] = _body[i] ? _body[i].color : Color.white;
            _flashTween = Tween.Custom(0f, 1f, _seconds, v =>
            {
                float k = Mathf.Sin(v * Mathf.PI); // in and out
                for (int i = 0; i < _body.Length; i++)
                    if (_body[i] && _body[i].gameObject.name != "PotionBottle")
                        _body[i].color = Color.Lerp(_baseColors[i], _flash, k * 0.75f);
            }).OnComplete(RestoreColors, warnIfTargetDestroyed: false);
        }

        private void RestoreColors()
        {
            if (_body == null) return;
            for (int i = 0; i < _body.Length; i++)
                if (_body[i] && _body[i].gameObject.name != "PotionBottle") _body[i].color = _baseColors[i];
        }
    }
}
