using LastDescent.Core;
using UnityEngine;

namespace LastDescent.FX
{
    /// <summary>Performs <see cref="FXEvents.DamageNumber"/> requests with pooled <see cref="DamageNumber"/>s.</summary>
    public class DamageNumberSpawner : MonoBehaviour
    {
        [SerializeField] private DamageNumber _prefab;
        [SerializeField] private DamageNumberSettings _settings;

        private void OnEnable()
        {
            FXEvents.DamageNumberRequested += Spawn;
            FXEvents.FloatTextRequested += SpawnText;
        }

        private void OnDisable()
        {
            FXEvents.DamageNumberRequested -= Spawn;
            FXEvents.FloatTextRequested -= SpawnText;
        }

        /// <summary>Show a floating label at <paramref name="position"/> (longer and smaller than a damage number).</summary>
        public void SpawnText(Vector2 position, string text, Color color)
        {
            if (!_prefab || string.IsNullOrEmpty(text)) return;
            var label = PoolRegistry.Get(_prefab, position, Quaternion.identity);
            if (label) label.Show(text, color, 0.8f, 1.2f, 1.8f);
        }

        /// <summary>Show a number at <paramref name="position"/>.</summary>
        public void Spawn(Vector2 position, float amount, DamageNumberKind kind)
        {
            if (!_prefab || !_settings) return;
            string text = DamageNumberFormatter.Format(amount, kind);
            if (text.Length == 0) return;

            var offset = new Vector2(Random.Range(-_settings.Spread, _settings.Spread), _settings.HeightOffset);
            var number = PoolRegistry.Get(_prefab, position + offset, Quaternion.identity);
            if (!number) return;
            number.Show(text, _settings.ColorFor(kind), DamageNumberFormatter.Scale(kind, _settings.CritScale),
                _settings.RiseHeight, _settings.Lifetime);
        }
    }
}
