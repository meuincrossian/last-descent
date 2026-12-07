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

        [TestCase(1f, 0f, 0)]
        [TestCase(1f, 1f, 1)]
        [TestCase(0f, 1f, 2)]
        [TestCase(-1f, 0.2f, 4)]
        [TestCase(0f, -1f, 6)]
        [TestCase(0.9f, -1f, 7)]
        public void Direction8_QuantizesToNearest45(float x, float y, int expected)
        {
            Assert.AreEqual(expected, GridMath.Direction8(new Vector2(x, y), 3));
        }

        [Test]
        public void Direction8_ZeroKeepsFallback() => Assert.AreEqual(5, GridMath.Direction8(Vector2.zero, 5));

        [Test]
        public void DirectionSteps_WrapsTheShortWay()
        {
            Assert.AreEqual(1, GridMath.DirectionSteps(0, 7));
            Assert.AreEqual(4, GridMath.DirectionSteps(2, 6));
            Assert.AreEqual(0, GridMath.DirectionSteps(3, 3));
        }

        [Test]
        public void IsFrontCell_FacingRight_IsTheThreeCellsOnTheRight()
        {
            var c = new Vector2Int(10, 10);
            Assert.IsTrue(GridMath.IsFrontCell(c, 0, new Vector2Int(11, 9)));
            Assert.IsTrue(GridMath.IsFrontCell(c, 0, new Vector2Int(11, 10)));
            Assert.IsTrue(GridMath.IsFrontCell(c, 0, new Vector2Int(11, 11)));
            Assert.IsFalse(GridMath.IsFrontCell(c, 0, new Vector2Int(10, 11)));
            Assert.IsFalse(GridMath.IsFrontCell(c, 0, new Vector2Int(9, 10)));
            Assert.IsFalse(GridMath.IsFrontCell(c, 0, c));
            Assert.IsFalse(GridMath.IsFrontCell(c, 0, new Vector2Int(12, 10)));
        }

        [Test]
        public void IsFrontCell_FacingDownRight_WrapsToRightAndDown()
        {
            var c = Vector2Int.zero;
            Assert.IsTrue(GridMath.IsFrontCell(c, 7, new Vector2Int(1, 0)));
            Assert.IsTrue(GridMath.IsFrontCell(c, 7, new Vector2Int(1, -1)));
            Assert.IsTrue(GridMath.IsFrontCell(c, 7, new Vector2Int(0, -1)));
            Assert.IsFalse(GridMath.IsFrontCell(c, 7, new Vector2Int(1, 1)));
        }

        [Test]
        public void NearestFrontCell_PicksFrontCellClosestToPointer()
        {
            var c = new Vector2Int(10, 10);
            Assert.AreEqual(new Vector2Int(11, 11), GridMath.NearestFrontCell(c, 0, new Vector2(13f, 15f)));
            Assert.AreEqual(new Vector2Int(11, 10), GridMath.NearestFrontCell(c, 0, new Vector2(20f, 10.5f)));
            // Pointer behind the Defender still lands on a front cell.
            Assert.AreEqual(new Vector2Int(11, 9), GridMath.NearestFrontCell(c, 0, new Vector2(5f, 2f)));
        }
    }
}
