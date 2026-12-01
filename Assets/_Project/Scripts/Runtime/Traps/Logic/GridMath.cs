using System.Collections.Generic;
using UnityEngine;

namespace LastDescent.Traps
{
    /// <summary>
    /// Trap grid math. One cell = one world unit; cell (x, y) covers [x, x+1) × [y, y+1),
    /// so its centre sits at (x + 0.5, y + 0.5), matching the map tiles.
    /// </summary>
    public static class GridMath
    {
        /// <summary>Cell that contains <paramref name="world"/>.</summary>
        public static Vector2Int WorldToCell(Vector2 world) =>
            new(Mathf.FloorToInt(world.x), Mathf.FloorToInt(world.y));

        /// <summary>World centre of <paramref name="cell"/>.</summary>
        public static Vector2 CellCenter(Vector2Int cell) => new(cell.x + 0.5f, cell.y + 0.5f);

        /// <summary>Snap a world point to the centre of its cell.</summary>
        public static Vector2 Snap(Vector2 world) => CellCenter(WorldToCell(world));

        /// <summary>Fill <paramref name="result"/> with the cells covered by a footprint anchored at <paramref name="anchor"/>.</summary>
        public static void Cells(Vector2Int anchor, IReadOnlyList<Vector2Int> footprint, List<Vector2Int> result)
        {
            result.Clear();
            if (footprint == null || footprint.Count == 0) { result.Add(anchor); return; }
            foreach (var offset in footprint) result.Add(anchor + offset);
        }

        /// <summary>
        /// Bounding box of a footprint in cells: <paramref name="size"/> is width × height,
        /// <paramref name="centerOffset"/> is the box centre relative to the anchor cell centre.
        /// </summary>
        public static void Bounds(IReadOnlyList<Vector2Int> footprint, out Vector2 size, out Vector2 centerOffset)
        {
            if (footprint == null || footprint.Count == 0) { size = Vector2.one; centerOffset = Vector2.zero; return; }
            Vector2Int min = footprint[0], max = footprint[0];
            foreach (var c in footprint) { min = Vector2Int.Min(min, c); max = Vector2Int.Max(max, c); }
            size = new Vector2(max.x - min.x + 1, max.y - min.y + 1);
            centerOffset = new Vector2((min.x + max.x) * 0.5f, (min.y + max.y) * 0.5f);
        }
    }
}
