using System.Collections.Generic;
using LastDescent.Core;
using LastDescent.Traps;
using NUnit.Framework;
using UnityEngine;

namespace LastDescent.Tests.Traps
{
    public class GridMathTests
    {
        [TestCase(0.2f, 0.9f, 0, 0)]
        [TestCase(23.5f, 33.5f, 23, 33)]
        [TestCase(-0.1f, -1.0f, -1, -1)]
        [TestCase(5.0f, 5.999f, 5, 5)]
        public void WorldToCell_FloorsBothAxes(float x, float y, int cx, int cy)
        {
            Assert.AreEqual(new Vector2Int(cx, cy), GridMath.WorldToCell(new Vector2(x, y)));
        }

        [Test]
        public void Snap_ReturnsCellCentreAtHalfUnits()
        {
            Assert.AreEqual(new Vector2(54.5f, 33.5f), GridMath.Snap(new Vector2(54.02f, 33.97f)));
            Assert.AreEqual(new Vector2(-0.5f, 0.5f), GridMath.Snap(new Vector2(-0.01f, 0.01f)));
        }

        [Test]
        public void Cells_AppliesFootprintOffsets()
        {
            var cells = new List<Vector2Int>();
            var footprint = new[] { new Vector2Int(-1, 0), Vector2Int.zero, new Vector2Int(1, 0) };
            GridMath.Cells(new Vector2Int(10, 4), footprint, cells);
            CollectionAssert.AreEqual(new[] { new Vector2Int(9, 4), new Vector2Int(10, 4), new Vector2Int(11, 4) }, cells);
        }

        [Test]
        public void Cells_EmptyFootprint_IsAnchorOnly()
        {
            var cells = new List<Vector2Int>();
            GridMath.Cells(new Vector2Int(3, 3), null, cells);
            CollectionAssert.AreEqual(new[] { new Vector2Int(3, 3) }, cells);
        }

        [Test]
        public void Bounds_ThreeWideFootprint_CentredOnAnchor()
        {
            GridMath.Bounds(new[] { new Vector2Int(-1, 0), Vector2Int.zero, new Vector2Int(1, 0) }, out var size, out var offset);
            Assert.AreEqual(new Vector2(3f, 1f), size);
            Assert.AreEqual(Vector2.zero, offset);
        }
    }
}
