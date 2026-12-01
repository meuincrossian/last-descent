using LastDescent.Core;
using UnityEngine;

namespace LastDescent.FX
{
    /// <summary>Performs <see cref="FXEvents.Spawn"/> requests using the <see cref="FXCatalog"/> and <see cref="PoolRegistry"/>.</summary>
    public class FXSpawner : SceneSingleton<FXSpawner>
    {
        [SerializeField] private FXCatalog _catalog;

        /// <summary>The catalog (also gives <see cref="HitFeedback"/> its flash material).</summary>
        public FXCatalog Catalog => _catalog;

        private void OnEnable() => FXEvents.SpawnRequested += OnSpawnRequested;
        private void OnDisable() => FXEvents.SpawnRequested -= OnSpawnRequested;

        /// <summary>Spawn an effect now. Returns the instance or null.</summary>
        public GameObject Spawn(FXType type, Vector2 position, Vector2 direction, float scale)
        {
            var prefab = _catalog ? _catalog.Get(type) : null;
            if (!prefab) return null;
            var rotation = direction.sqrMagnitude > 0.0001f
                ? Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg)
                : Quaternion.identity;
            var go = PoolRegistry.Get(prefab, new Vector3(position.x, position.y, 0f), rotation);
            if (go && go.TryGetComponent(out PooledParticle particle)) particle.SetScale(scale);
            return go;
        }

        private void OnSpawnRequested(FXType type, Vector2 position, Vector2 direction, float scale) =>
            Spawn(type, position, direction, scale);
    }
}
