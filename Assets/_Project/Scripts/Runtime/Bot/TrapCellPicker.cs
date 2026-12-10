using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastDescent.Bot
{
    /// <summary>
    /// Pure function that picks where the bot Defender puts its next trap: a free grid cell inside the corridor,
    /// as close as possible to the corridor's horizontal center line, spaced from other traps, nearest to the bot.
    /// Corridors run along x, so the center line is the zone's center y.
    /// </summary>
    public static class TrapCellPicker
    {
        /// <summary>Grid cell index of a world point (cells are <paramref name="cellSize"/> wide, aligned to <paramref name="origin"/>).</summary>
        public static Vector2Int CellOf(Vector2 world, float cellSize, Vector2 origin) =>
            new(Mathf.FloorToInt((world.x - origin.x) / cellSize), Mathf.FloorToInt((world.y - origin.y) / cellSize));

        /// <summary>World center of a grid cell.</summary>
        public static Vector2 CenterOf(Vector2Int cell, float cellSize, Vector2 origin) =>
            origin + new Vector2((cell.x + 0.5f) * cellSize, (cell.y + 0.5f) * cellSize);

        /// <summary>
        /// Pick a cell. Candidates are cells whose centers lie inside <paramref name="zone"/> and within
        /// <paramref name="maxRowsFromCenter"/> rows of the center line. Cells closer than <paramref name="minSpacing"/>
        /// (Chebyshev distance, in cells) to an occupied cell are skipped. Ranking: fewest rows from the center line,
        /// then shortest distance to <paramref name="botPosition"/>, then smallest x (deterministic).
        /// </summary>
        /// <returns>True and the cell center if a cell was found.</returns>
        public static bool TryPick(Rect zone, float cellSize, Vector2 origin, Vector2 botPosition,
            ICollection<Vector2Int> occupied, int minSpacing, int maxRowsFromCenter, out Vector2 cellCenter)
        {
            cellCenter = default;
            if (cellSize <= 0f || zone.width <= 0f || zone.height <= 0f) return false;

            Vector2Int min = CellOf(zone.min, cellSize, origin);
            Vector2Int max = CellOf(zone.max, cellSize, origin);
            int centerRow = CellOf(zone.center, cellSize, origin).y;

            bool found = false;
            int bestRows = int.MaxValue; float bestDist = float.MaxValue; int bestX = int.MaxValue;

            for (int y = min.y; y <= max.y; y++)
            {
                int rows = Math.Abs(y - centerRow);
                if (rows > maxRowsFromCenter) continue;
                for (int x = min.x; x <= max.x; x++)
                {
                    var cell = new Vector2Int(x, y);
                    Vector2 c = CenterOf(cell, cellSize, origin);
                    if (!zone.Contains(c) || IsCrowded(cell, occupied, minSpacing)) continue;

                    float d = (c - botPosition).sqrMagnitude;
                    bool better = rows < bestRows
                                  || (rows == bestRows && d < bestDist - 1e-4f)
                                  || (rows == bestRows && Mathf.Abs(d - bestDist) <= 1e-4f && x < bestX);
                    if (!better) continue;
                    found = true; bestRows = rows; bestDist = d; bestX = x; cellCenter = c;
                }
            }
            return found;
        }

        private static bool IsCrowded(Vector2Int cell, ICollection<Vector2Int> occupied, int minSpacing)
        {
            if (occupied == null) return false;
            foreach (var o in occupied)
            {
                int cheb = Math.Max(Math.Abs(o.x - cell.x), Math.Abs(o.y - cell.y));
                if (cheb < Math.Max(1, minSpacing)) return true;
            }
            return false;
        }
    }
}
