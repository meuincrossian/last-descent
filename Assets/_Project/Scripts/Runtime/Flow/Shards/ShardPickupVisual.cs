using PrimeTween;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace LastDescent.Flow
{
    /// <summary>
    /// Local-only shard pickup: pops out of the pillar, glows for about a second, then flies into its collector
    /// and disappears. Purely visual — the inventory is changed by <see cref="ShardSystem"/> on the server.
    /// </summary>
    public class ShardPickupVisual : MonoBehaviour
    {
        /// <summary>Seconds of the final flight to the collector.</summary>
        public const float FlySeconds = 0.35f;

        [SerializeField] private SpriteRenderer _sprite;
        [SerializeField] private Light2D _light;
        [SerializeField] private ParticleSystem _sparkles;
        [SerializeField, Min(0f)] private float _popHeight = 1.2f;

        /// <summary>Play the beat. <paramref name="target"/> may be null (the shard floats up and fades).</summary>
        public void Play(ShardDefinition def, Transform target, float glowSeconds)
        {
            if (_sprite) { _sprite.sprite = def.Sprite ? def.Sprite : _sprite.sprite; _sprite.color = Color.white; }
            if (_light) _light.color = def.Color;
            if (_sparkles) { var main = _sparkles.main; main.startColor = def.Color; _sparkles.Play(); }

            var start = transform.position;
            var top = start + Vector3.up * _popHeight;
            transform.localScale = Vector3.zero;

            var seq = Sequence.Create()
                .Group(Tween.Scale(transform, 1f, 0.25f, Ease.OutBack))
                .Group(Tween.Position(transform, top, 0.35f, Ease.OutQuad));
            if (_light) seq.Group(Tween.Custom(0f, 2.5f, glowSeconds, v => { if (_light) _light.intensity = v; }, Ease.InOutSine, 2, CycleMode.Yoyo));
            seq.ChainDelay(Mathf.Max(0f, glowSeconds - 0.35f))
               .ChainCallback(() => FlyTo(target));
        }

        private void FlyTo(Transform target)
        {
            if (!this) return;
            Vector3 end = target ? target.position : transform.position + Vector3.up * 2f;
            Sequence.Create()
                .Group(Tween.Position(transform, end, FlySeconds, Ease.InQuad))
                .Group(Tween.Scale(transform, 0.2f, FlySeconds, Ease.InQuad))
                .ChainCallback(() => { if (this) Destroy(gameObject); });
        }
    }
}
