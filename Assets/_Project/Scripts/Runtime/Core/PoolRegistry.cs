using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace LastDescent.Core
{
    /// <summary>
    /// One <see cref="ObjectPool{T}"/> per prefab for objects that are NOT networked
    /// (hit sparks, damage numbers, cosmetic bullets, shell casings).
    /// Networked objects go through NGO spawning instead.
    /// </summary>
    public static class PoolRegistry
    {
        private static readonly Dictionary<GameObject, ObjectPool<GameObject>> Pools = new();
        private static readonly Dictionary<GameObject, GameObject> PrefabOf = new();
        private static Transform _root;

        /// <summary>Take an instance of <paramref name="prefab"/> at a position.</summary>
        public static GameObject Get(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (!prefab) return null;
            if (!Pools.TryGetValue(prefab, out var pool))
            {
                pool = CreatePool(prefab);
                Pools[prefab] = pool;
            }
            var go = pool.Get();
            while (!go) go = pool.Get(); // instances die with their scene; skip the dead ones
            go.transform.SetPositionAndRotation(position, rotation);
            go.SetActive(true);
            foreach (var p in go.GetComponents<IPooled>()) p.OnTakenFromPool();
            return go;
        }

        /// <summary>Take an instance and return a component on it.</summary>
        public static T Get<T>(T prefab, Vector3 position, Quaternion rotation) where T : Component
        {
            var go = prefab ? Get(prefab.gameObject, position, rotation) : null;
            return go ? go.GetComponent<T>() : null;
        }

        /// <summary>Give an instance back. Objects not from a pool are destroyed.</summary>
        public static void Release(GameObject instance)
        {
            if (!instance) return;
            if (PrefabOf.TryGetValue(instance, out var prefab) && Pools.TryGetValue(prefab, out var pool))
            {
                if (instance.activeSelf) pool.Release(instance);
            }
            else Object.Destroy(instance);
        }

        /// <summary>Drop every pool (scene change).</summary>
        public static void Clear()
        {
            foreach (var pool in Pools.Values) pool.Dispose();
            Pools.Clear();
            PrefabOf.Clear();
        }

        private static ObjectPool<GameObject> CreatePool(GameObject prefab) => new(
            createFunc: () =>
            {
                if (!_root) _root = new GameObject("[Pools]").transform;
                var go = Object.Instantiate(prefab, _root);
                PrefabOf[go] = prefab;
                return go;
            },
            actionOnRelease: go => { go.SetActive(false); go.transform.SetParent(_root); },
            actionOnDestroy: go => { PrefabOf.Remove(go); Object.Destroy(go); },
            collectionCheck: false,
            defaultCapacity: 16,
            maxSize: 256);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Pools.Clear(); PrefabOf.Clear(); _root = null;
            UnityEngine.SceneManagement.SceneManager.sceneUnloaded -= OnSceneUnloaded;
            UnityEngine.SceneManagement.SceneManager.sceneUnloaded += OnSceneUnloaded;
        }

        // The [Pools] root lives in the active scene, so its instances are destroyed with it: start fresh.
        private static void OnSceneUnloaded(UnityEngine.SceneManagement.Scene _)
        {
            if (_root) return;
            Pools.Clear();
            PrefabOf.Clear();
        }
    }
}
