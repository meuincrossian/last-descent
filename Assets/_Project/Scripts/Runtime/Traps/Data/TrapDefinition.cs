using System;
using System.Collections.Generic;
using LastDescent.Core;
using UnityEngine;

namespace LastDescent.Traps
{
    /// <summary>
    /// Stats of a trap at one level. Each trap reads only the fields it needs
    /// (see the trap's class summary for what Cooldown/Duration/Speed/Range mean there).
    /// </summary>
    [Serializable]
    public struct TrapLevelStats
    {
        [Tooltip("Damage per hit (or per tick for damage over time).")]
        public float Damage;
        [Tooltip("Seconds between hits on the same target, or the trap's cycle period.")]
        public float Cooldown;
        [Tooltip("Reach in world units (towers).")]
        public float Range;
        [Tooltip("Speed multiplier while slowed (0.45 = 45% speed). 1 = no slow.")]
        [Range(0f, 1f)] public float SlowFactor;
        [Tooltip("Effect duration in seconds (spikes up-time, slow linger, root time; 0 = forever).")]
        public float Duration;
        [Tooltip("Motion speed: saw cells/s, axe degrees/s, bolt units/s.")]
        public float Speed;
        [Tooltip("Visual tint at this level.")]
        public Color Tint;
        [Tooltip("Visual scale at this level.")]
        public float Scale;
    }

    /// <summary>
    /// Data for one buildable trap: prefab, grid footprint, Scrap cost, refund and per-level stats.
    /// Also an <see cref="ItemDefinition"/> so chests/the trader can reference traps.
    /// </summary>
    [CreateAssetMenu(menuName = "LastDescent/Traps/Trap Definition", fileName = "Trap_")]
    public class TrapDefinition : ItemDefinition
    {
        [Tooltip("Networked prefab with a Trap component and a NetworkObject.")]
        [SerializeField] private GameObject _prefab;
        [Tooltip("Sprite shown in the placement ghost.")]
        [SerializeField] private Sprite _ghostSprite;
        [Tooltip("Cells covered, relative to the anchor cell under the cursor.")]
        [SerializeField] private Vector2Int[] _footprint = { Vector2Int.zero };
        [Tooltip("Price of one placement, paid in gold (HUD design: traps are bought with gold).")]
        [SerializeField, Min(0)] private int _scrapCost = 20;
        [Tooltip("Seconds before this trap slot can place again (HUD design: traps recharge over time).")]
        [SerializeField, Min(0f)] private float _placeCooldown = 6f;
        [Tooltip("Fraction of the invested scrap returned when sold.")]
        [SerializeField, Range(0f, 1f)] private float _sellRefund = 0.5f;
        [Tooltip("Level 1..N stats. Max level = number of entries.")]
        [SerializeField] private TrapLevelStats[] _levels = new TrapLevelStats[1];
        [Tooltip("Solid structure: carves the navmesh so enemies walk around it.")]
        [SerializeField] private bool _blocksMovement;

        /// <summary>Networked prefab to spawn.</summary>
        public GameObject Prefab => _prefab;
        /// <summary>Placement ghost sprite (falls back to the icon).</summary>
        public Sprite GhostSprite => _ghostSprite ? _ghostSprite : Icon;
        /// <summary>Cells covered relative to the anchor.</summary>
        public IReadOnlyList<Vector2Int> Footprint => _footprint;
        /// <summary>Gold to build (field kept as scrapCost for existing data).</summary>
        public int ScrapCost => _scrapCost;
        /// <summary>Gold to build.</summary>
        public int Price => _scrapCost;
        /// <summary>Seconds a trap slot recharges after placing this trap.</summary>
        public float PlaceCooldown => _placeCooldown;
        /// <summary>Fraction of invested scrap refunded on sale.</summary>
        public float SellRefund => _sellRefund;
        /// <summary>Highest level.</summary>
        public int MaxLevel => Mathf.Max(1, _levels?.Length ?? 0);
        /// <summary>True for solid structures (towers).</summary>
        public bool BlocksMovement => _blocksMovement;

        /// <summary>Stats at <paramref name="level"/> (1-based, clamped).</summary>
        public TrapLevelStats Stats(int level)
        {
            if (_levels == null || _levels.Length == 0) return default;
            return _levels[Mathf.Clamp(level - 1, 0, _levels.Length - 1)];
        }
    }
}
