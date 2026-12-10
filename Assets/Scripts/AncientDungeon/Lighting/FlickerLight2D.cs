using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace AncientDungeon
{
    /// <summary>
    /// Loops a Light2D so it feels alive: flame flicker (fast, noisy, slight position wobble),
    /// slow pulse (golem eyes, rune) or a soft shimmer (moonlight).
    /// </summary>
    [RequireComponent(typeof(Light2D))]
    public class FlickerLight2D : MonoBehaviour
    {
        public enum Mode { Flame, Pulse, Shimmer }

        public Mode mode = Mode.Flame;
        [Tooltip("Relative intensity swing, 0.12 = ±12%.")]
        [Range(0f, 0.6f)] public float intensityAmount = 0.12f;
        [Tooltip("Relative radius swing, 0.04 = ±4%.")]
        [Range(0f, 0.3f)] public float radiusAmount = 0.04f;
        [Tooltip("Max offset of the light position, in units (a flame's light 'shakes').")]
        [Range(0f, 0.5f)] public float wobble = 0.04f;
        [Tooltip("Flame only: the light leans upwards when the flame flares, like a licking tongue of fire.")]
        [Range(0f, 0.3f)] public float rise = 0f;
        [Tooltip("Flame only: chance per second of a short 'gust' that makes the flame dip and sway.")]
        [Range(0f, 1f)] public float gustRate = 0f;
        [Tooltip("Cycles per second.")]
        public float speed = 3f;
        [Tooltip("Extra multiplier set by gameplay (e.g. the spawn pillar flares when enemies appear).")]
        public float boost = 1f;

        Light2D _light;
        float _baseIntensity, _baseOuter, _baseInner, _seed;
        float _gust, _gustDir = 1f;
        Vector3 _basePos;

        void Awake()
        {
            _light = GetComponent<Light2D>();
            _baseIntensity = _light.intensity;
            _baseOuter = _light.pointLightOuterRadius;
            _baseInner = _light.pointLightInnerRadius;
            _basePos = transform.localPosition;
            _seed = Random.value * 100f;
        }

        void OnDisable()
        {
            if (_light == null) return;
            _light.intensity = _baseIntensity;
            _light.pointLightOuterRadius = _baseOuter;
            _light.pointLightInnerRadius = _baseInner;
            transform.localPosition = _basePos;
        }

        void Update()
        {
            float t = Time.time * speed;
            float n; // -1..1
            switch (mode)
            {
                case Mode.Flame:
                    // two noise octaves: slow breathing + quick crackle
                    n = (Mathf.PerlinNoise(t, _seed) - 0.5f) * 1.4f + (Mathf.PerlinNoise(t * 3.1f, _seed + 7f) - 0.5f) * 0.6f;
                    break;
                case Mode.Pulse:
                    n = Mathf.Sin((t + _seed) * Mathf.PI * 2f);
                    break;
                default:
                    n = (Mathf.PerlinNoise(t * 0.5f, _seed) - 0.5f) * 2f;
                    break;
            }

            // occasional gust: the flame ducks and leans to one side for a moment
            if (mode == Mode.Flame && gustRate > 0f)
            {
                if (_gust <= 0f && Random.value < gustRate * Time.deltaTime) { _gust = 1f; _gustDir = Random.value < 0.5f ? -1f : 1f; }
                _gust = Mathf.Max(0f, _gust - Time.deltaTime * 2.5f);
            }
            float g = Mathf.Sin(_gust * Mathf.PI); // 0 -> 1 -> 0 over the gust

            _light.intensity = _baseIntensity * boost * Mathf.Max(0.05f, 1f + n * intensityAmount - g * intensityAmount);
            float r = 1f + n * radiusAmount - g * radiusAmount;
            _light.pointLightOuterRadius = _baseOuter * r;
            _light.pointLightInnerRadius = _baseInner * r;

            if (wobble > 0f || rise > 0f)
            {
                float wx = Mathf.PerlinNoise(t * 1.7f, _seed + 31f) - 0.5f;
                float wy = Mathf.PerlinNoise(_seed + 53f, t * 1.7f) - 0.5f;
                var offset = new Vector3(wx, wy, 0f) * (wobble * 2f);
                if (mode == Mode.Flame) offset += new Vector3(g * _gustDir * wobble * 1.5f, Mathf.Max(0f, n) * rise, 0f);
                transform.localPosition = _basePos + offset;
            }
        }
    }
}
