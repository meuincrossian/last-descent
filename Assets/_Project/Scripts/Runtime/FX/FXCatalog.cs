using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastDescent.FX
{
    /// <summary>FX prefabs and shared materials, built by <c>PresentationBuilder</c>.</summary>
    [CreateAssetMenu(menuName = "LastDescent/FX/FX Catalog", fileName = "FXCatalog")]
    public class FXCatalog : ScriptableObject
    {
        /// <summary>One mapping row.</summary>
        [Serializable]
        public struct Entry
        {
            /// <summary>Effect type.</summary>
            public FXType Type;
            /// <summary>Particle prefab (with <see cref="PooledParticle"/>).</summary>
            public GameObject Prefab;
        }

        [SerializeField] private List<Entry> _entries = new();
        [Tooltip("Unlit material that paints a sprite in a solid colour (hit flash).")]
        [SerializeField] private Material _flashMaterial;

        /// <summary>All rows (editor builder).</summary>
        public List<Entry> Entries => _entries;
        /// <summary>Hit-flash material.</summary>
        public Material FlashMaterial { get => _flashMaterial; set => _flashMaterial = value; }

        /// <summary>Prefab for <paramref name="type"/>, or null.</summary>
        public GameObject Get(FXType type)
        {
            foreach (var e in _entries) if (e.Type == type) return e.Prefab;
            return null;
        }
    }
}
