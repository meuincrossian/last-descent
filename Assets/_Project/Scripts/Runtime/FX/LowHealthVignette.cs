using LastDescent.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastDescent.FX
{
    /// <summary>
    /// Red pulsing vignette while the LOCAL player's Health is below the threshold (30%).
    /// Drives the weight of a dedicated global <see cref="Volume"/> whose profile holds a red Vignette.
    /// </summary>
    public class LowHealthVignette : MonoBehaviour
    {
        [SerializeField] private Volume _volume;
        [SerializeField, Range(0f, 1f)] private float _threshold = 0.3f;
        [SerializeField, Range(0f, 0.2f)] private float _hysteresis = 0.03f;
        [SerializeField, Min(0f)] private float _pulseSpeed = 4f;
        [Tooltip("How fast the weight follows its target (per second).")]
        [SerializeField, Min(0.1f)] private float _response = 4f;

        private LowHealthRules _rules;
        private Health _health;

        private void Awake()
        {
            _rules = new LowHealthRules(_threshold, _hysteresis);
            if (_volume) _volume.weight = 0f;
        }

        private void OnEnable() => GameEvents.LocalPlayerSpawned += OnLocalPlayerSpawned;
        private void OnDisable() => GameEvents.LocalPlayerSpawned -= OnLocalPlayerSpawned;

        private void OnLocalPlayerSpawned(GameObject player) => _health = player ? player.GetComponent<Health>() : null;

        private void Update()
        {
            if (!_volume) return;
            float target = 0f;
            if (_health)
            {
                float fraction = _health.Fraction;
                _rules.Update(fraction, _health.IsAlive);
                target = _rules.PulseWeight(fraction, Time.unscaledTime, _pulseSpeed);
            }
            _volume.weight = Mathf.MoveTowards(_volume.weight, target, _response * Time.unscaledDeltaTime);
        }
    }
}
