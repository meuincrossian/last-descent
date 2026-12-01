using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastDescent.Traps
{
    /// <summary>
    /// Grid occupancy: which trap covers which cell. Every machine keeps its own copy, filled by
    /// traps as they spawn/despawn over the network, so clients can preview placement too.
    /// </summary>
    public static class TrapRegistry
    {
        private static readonly Dictionary<Vector2Int, Trap> _cells = new();
        private static readonly List<Trap> _traps = new();

        /// <summary>Every live trap on this machine.</summary>
        public static IReadOnlyList<Trap> All => _traps;
        /// <summary>Raised after a trap is added or removed.</summary>
        public static event Action Changed;

        /// <summary>Claim <paramref name="cells"/> for <paramref name="trap"/>. Cells already taken stay with their owner.</summary>
        public static void Register(Trap trap, IReadOnlyList<Vector2Int> cells)
        {
            if (!trap) return;
            foreach (var c in cells) _cells.TryAdd(c, trap);
            if (!_traps.Contains(trap)) _traps.Add(trap);
            Changed?.Invoke();
        }

        /// <summary>Free every cell held by <paramref name="trap"/>.</summary>
        public static void Unregister(Trap trap)
        {
            if (!_traps.Remove(trap)) return;
            var freed = new List<Vector2Int>();
            foreach (var kv in _cells) if (kv.Value == trap) freed.Add(kv.Key);
            foreach (var c in freed) _cells.Remove(c);
            Changed?.Invoke();
        }

        /// <summary>True if a trap covers <paramref name="cell"/>.</summary>
        public static bool IsOccupied(Vector2Int cell) => _cells.TryGetValue(cell, out var t) && t;

        /// <summary>Trap covering <paramref name="cell"/>, or null.</summary>
        public static Trap At(Vector2Int cell) => _cells.TryGetValue(cell, out var t) && t ? t : null;

        /// <summary>Trap covering the cell under <paramref name="world"/>, or null.</summary>
        public static Trap AtWorld(Vector2 world) => At(GridMath.WorldToCell(world));

        /// <summary>Tests and scene unload.</summary>
        public static void Clear() { _cells.Clear(); _traps.Clear(); Changed = null; }
    }
}
