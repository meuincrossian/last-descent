using LastDescent.Core;
using UnityEngine;

namespace LastDescent.FX
{
    /// <summary>Performs <see cref="FXEvents.DamageNumber"/> requests with pooled <see cref="DamageNumber"/>s.</summary>
    public class DamageNumberSpawner : MonoBehaviour
    {
        [SerializeField] private DamageNumber _prefab;
        [SerializeField] private DamageNumberSettings _settings;

        private void OnEnable() => FXEvents.DamageNumberRequested += Spawn;
        private void OnDisable() => FXEvents.DamageNumberRequested -= Spawn;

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
