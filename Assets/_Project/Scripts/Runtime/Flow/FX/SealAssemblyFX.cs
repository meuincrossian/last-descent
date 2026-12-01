using System.Collections.Generic;
using PrimeTween;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace LastDescent.Flow
{
    /// <summary>
    /// Local cinematic after the Guardian falls (GDD §7): the four shards rise, fly to the room centre and
    /// merge into the Ancient Seal; the sealed altar opens and a map projection appears on the wall.
    /// </summary>
    public class SealAssemblyFX : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer _shardPrefab;
        [SerializeField] private SpriteRenderer _seal;
        [SerializeField] private Light2D _sealLight;
        [SerializeField] private SpriteRenderer _altar;
        [SerializeField] private Sprite _altarOpenSprite;
        [SerializeField] private SpriteRenderer _mapProjection;
        [SerializeField] private LineRenderer _projectionBeam;
        [SerializeField, Min(0.1f)] private float _riseHeight = 1.5f;

        private readonly List<SpriteRenderer> _spawned = new();

        private void Awake()
        {
            if (_seal) { _seal.transform.localScale = Vector3.zero; _seal.enabled = false; }
            if (_sealLight) _sealLight.enabled = false;
            if (_mapProjection) { _mapProjection.enabled = false; SetAlpha(_mapProjection, 0f); }
            if (_projectionBeam) _projectionBeam.enabled = false;
        }

        /// <summary>
        /// Play over about <paramref name="seconds"/>. Shards start around <paramref name="from"/>, merge at
        /// <paramref name="center"/>; the altar and projection use <paramref name="altar"/> / <paramref name="wall"/>.
        /// </summary>
        public void Play(IReadOnlyList<ShardDefinition> shards, Vector3 from, Vector3 center, Vector3 altar, Vector3 wall, float seconds)
        {
            float rise = seconds * 0.25f, fly = seconds * 0.3f, merge = seconds * 0.15f, reveal = seconds * 0.3f;
            for (int i = 0; i < shards.Count; i++)
            {
                if (!_shardPrefab || !shards[i]) continue;
                float angle = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                var offset = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * 1.2f;
                var s = Instantiate(_shardPrefab, from + offset, Quaternion.identity, transform);
                s.sprite = shards[i].Sprite ? shards[i].Sprite : s.sprite;
                s.enabled = true;
                _spawned.Add(s);
                var corner = center + offset * 0.8f;
                Sequence.Create()
                    .Chain(Tween.Position(s.transform, from + offset + Vector3.up * _riseHeight, rise, Ease.OutSine))
                    .Chain(Tween.Position(s.transform, corner, fly, Ease.InOutCubic))
                    .Chain(Tween.Position(s.transform, center, merge, Ease.InBack))
                    .Group(Tween.Scale(s.transform, 0.3f, merge, Ease.InBack));
            }

            if (_seal) _seal.transform.position = center;
            if (_sealLight) _sealLight.transform.position = center;
            Sequence.Create()
                .ChainDelay(rise + fly + merge)
                .ChainCallback(() => Merge())
                .ChainDelay(0.4f)
                .ChainCallback(() => OpenAltar(altar))
                .ChainCallback(() => Project(center, wall, reveal));
        }

        private void Merge()
        {
            foreach (var s in _spawned) if (s) Destroy(s.gameObject);
            _spawned.Clear();
            if (_seal)
            {
                _seal.enabled = true;
                Tween.Scale(_seal.transform, 0f, 1.2f, 0.5f, Ease.OutBack);
                Tween.LocalEulerAngles(_seal.transform, Vector3.zero, new Vector3(0f, 0f, 360f), 6f, Ease.Linear, -1);
            }
            if (_sealLight)
            {
                _sealLight.enabled = true;
                Tween.Custom(6f, 1.5f, 0.8f, v => { if (_sealLight) _sealLight.intensity = v; }, Ease.OutQuad);
            }
        }

        private void OpenAltar(Vector3 altar)
        {
            if (!_altar) return;
            _altar.transform.position = altar;
            _altar.enabled = true;
            if (_altarOpenSprite) _altar.sprite = _altarOpenSprite;
            Tween.PunchScale(_altar.transform, Vector3.one * 0.25f, 0.4f);
        }

        private void Project(Vector3 center, Vector3 wall, float seconds)
        {
            if (_projectionBeam)
            {
                _projectionBeam.enabled = true;
                _projectionBeam.positionCount = 2;
                _projectionBeam.SetPosition(0, center);
                _projectionBeam.SetPosition(1, center);
                var beam = _projectionBeam;
                Tween.Custom(0f, 1f, seconds * 0.5f, t => { if (beam) beam.SetPosition(1, Vector3.Lerp(center, wall, t)); }, Ease.OutSine);
            }
            if (_mapProjection)
            {
                _mapProjection.transform.position = wall;
                _mapProjection.enabled = true;
                var map = _mapProjection;
                Tween.Custom(0f, 0.85f, seconds, a => { if (map) SetAlpha(map, a); }, Ease.InOutSine, startDelay: seconds * 0.4f);
            }
        }

        private static void SetAlpha(SpriteRenderer r, float a)
        {
            var c = r.color; c.a = a; r.color = c;
        }
    }
}
