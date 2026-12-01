using UnityEngine;

namespace LastDescent.FX
{
    /// <summary>Tunables for floating damage numbers.</summary>
    [CreateAssetMenu(menuName = "LastDescent/FX/Damage Number Settings", fileName = "DamageNumberSettings")]
    public class DamageNumberSettings : ScriptableObject
    {
        [SerializeField] private Color _normal = new(1f, 0.95f, 0.85f);
        [SerializeField] private Color _critical = new(1f, 0.75f, 0.2f);
        [SerializeField] private Color _heal = new(0.45f, 1f, 0.5f);
        [SerializeField] private Color _playerHurt = new(1f, 0.3f, 0.3f);
        [SerializeField, Min(1f)] private float _critScale = 1.5f;
        [SerializeField, Min(0f)] private float _riseHeight = 0.9f;
        [SerializeField, Min(0.05f)] private float _lifetime = 0.7f;
        [Tooltip("Random horizontal spread so stacked numbers don't overlap.")]
        [SerializeField, Min(0f)] private float _spread = 0.3f;
        [Tooltip("Spawn offset above the hit position.")]
        [SerializeField] private float _heightOffset = 0.7f;

        /// <summary>Crit size multiplier.</summary>
        public float CritScale => _critScale;
        /// <summary>Units the number floats up.</summary>
        public float RiseHeight => _riseHeight;
        /// <summary>Seconds on screen.</summary>
        public float Lifetime => _lifetime;
        /// <summary>Horizontal jitter.</summary>
        public float Spread => _spread;
        /// <summary>Vertical spawn offset.</summary>
        public float HeightOffset => _heightOffset;

        /// <summary>Colour for a kind.</summary>
        public Color ColorFor(DamageNumberKind kind) => kind switch
        {
            DamageNumberKind.Critical => _critical,
            DamageNumberKind.Heal => _heal,
            DamageNumberKind.PlayerHurt => _playerHurt,
            _ => _normal,
        };
    }
}
