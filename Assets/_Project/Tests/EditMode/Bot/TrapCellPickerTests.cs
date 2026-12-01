using System.Collections.Generic;
using LastDescent.Bot;
using NUnit.Framework;
using UnityEngine;

namespace LastDescent.Tests.Bot
{
    public class TrapCellPickerTests
    {
        // Corridor 10 wide (x 0..10), 3 tall (y 0..3): center row is y = 1, cell centers at .5.
        private static readonly Rect Corridor = new(0f, 0f, 10f, 3f);

        private static bool Pick(Vector2 bot, ICollection<Vector2Int> occupied, out Vector2 cell, int spacing = 2, int rows = 1) =>
            TrapCellPicker.TryPick(Corridor, 1f, Vector2.zero, bot, occupied, spacing, rows, out cell);

        [Test]
        public void Picks_CenterLineCell_NearestToBot()
        {
            Assert.IsTrue(Pick(new Vector2(6.2f, 2.8f), null, out var cell));
            Assert.AreEqual(new Vector2(6.5f, 1.5f), cell);
        }

        [Test]
        public void Skips_CellsTooCloseToExistingTraps()
        {
            var occupied = new List<Vector2Int> { new(6, 1) };
            Assert.IsTrue(Pick(new Vector2(6.5f, 1.5f), occupied, out var cell));
            Assert.AreEqual(1.5f, cell.y, 1e-4f, "stays on the center line");
            Assert.GreaterOrEqual(Mathf.Abs(cell.x - 6.5f), 2f, "respects spacing of 2 cells");
        }

        [Test]
        public void Uses_AdjacentRow_WhenCenterLineIsFull()
        {
            var occupied = new List<Vector2Int>();
            for (int x = 0; x < 10; x++) occupied.Add(new Vector2Int(x, 1));
            Assert.IsTrue(Pick(new Vector2(3.5f, 1.5f), occupied, out var cell, spacing: 1));
            Assert.AreEqual(3.5f, cell.x, 1e-4f);
            Assert.AreNotEqual(1.5f, cell.y);
        }

        [Test]
        public void ReturnsFalse_WhenNoFreeCell()
        {
            var occupied = new List<Vector2Int>();
            for (int y = 0; y < 3; y++) for (int x = 0; x < 10; x++) occupied.Add(new Vector2Int(x, y));
            Assert.IsFalse(Pick(Vector2.zero, occupied, out _, spacing: 1));
        }

        [Test]
        public void ReturnsFalse_ForEmptyZone() =>
            Assert.IsFalse(TrapCellPicker.TryPick(new Rect(0, 0, 0, 0), 1f, Vector2.zero, Vector2.zero, null, 1, 1, out _));

        [Test]
        public void Tie_BreaksTowardSmallerX()
        {
            // Bot exactly between cells 4 and 5 on the center row.
            Assert.IsTrue(Pick(new Vector2(5f, 1.5f), null, out var cell));
            Assert.AreEqual(4.5f, cell.x, 1e-4f);
        }
    }
}
