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

        /// <summary>
        /// The 8 neighbour offsets of a cell, indexed by 8-way direction: 0 = +X (right), then counter-clockwise
        /// in 45° steps (1 = up-right, 2 = up, ... 6 = down, 7 = down-right).
        /// </summary>
        public static readonly Vector2Int[] Neighbours =
        {
            new(1, 0), new(1, 1), new(0, 1), new(-1, 1), new(-1, 0), new(-1, -1), new(0, -1), new(1, -1),
        };

        /// <summary>8-way direction index (see <see cref="Neighbours"/>) closest to <paramref name="dir"/>; a zero vector keeps <paramref name="fallback"/>.</summary>
        public static int Direction8(Vector2 dir, int fallback)
        {
            if (dir.sqrMagnitude < 1e-4f) return fallback;
            int step = Mathf.RoundToInt(Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg / 45f);
            return ((step % 8) + 8) % 8;
        }

        /// <summary>Steps (0..4) between two 8-way directions, the short way round.</summary>
        public static int DirectionSteps(int a, int b)
        {
            int d = (((a - b) % 8) + 8) % 8;
            return d > 4 ? 8 - d : d;
        }

        /// <summary>
        /// True if <paramref name="cell"/> is one of the 3 front cells of <paramref name="center"/> facing
        /// <paramref name="facing"/>: the neighbour in that direction and the two neighbours on either side of it.
        /// </summary>
        public static bool IsFrontCell(Vector2Int center, int facing, Vector2Int cell)
        {
            var offset = cell - center;
            for (int k = -1; k <= 1; k++)
                if (Neighbours[(facing + k + 8) % 8] == offset) return true;
            return false;
        }

        /// <summary>The front cell of <paramref name="center"/> facing <paramref name="facing"/> whose centre is nearest <paramref name="world"/>.</summary>
        public static Vector2Int NearestFrontCell(Vector2Int center, int facing, Vector2 world)
        {
            Vector2Int best = center + Neighbours[facing];
            float bestDist = (CellCenter(best) - world).sqrMagnitude;
            for (int k = -1; k <= 1; k += 2)
            {
                var cell = center + Neighbours[(facing + k + 8) % 8];
                float d = (CellCenter(cell) - world).sqrMagnitude;
                if (d < bestDist) { best = cell; bestDist = d; }
            }
            return best;
        }
    }
}
