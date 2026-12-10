using System.Collections.Generic;
using LastDescent.Core;
using LastDescent.Traps;
using NUnit.Framework;
using UnityEngine;

namespace LastDescent.Tests.Traps
{
    public class PlacementRulesTests
    {
        private static readonly Vector2Int[] OneCell = { new(5, 5) };
        private static readonly Vector2Int[] ThreeCells = { new(4, 5), new(5, 5), new(6, 5) };

        private static BuildResult Validate(PlayerRole role = PlayerRole.Defender, bool hasDef = true, int scrap = 100,
            int cost = 20, IReadOnlyList<Vector2Int> cells = null, System.Func<Vector2Int, bool> zone = null,
            System.Func<Vector2Int, bool> occupied = null, System.Func<Vector2Int, bool> blocked = null) =>
            PlacementRules.Validate(role, hasDef, scrap, cost, cells ?? OneCell,
                zone ?? (_ => true), occupied ?? (_ => false), blocked ?? (_ => false));

        [Test] public void AllGood_IsOk() => Assert.AreEqual(BuildResult.Ok, Validate());
        [Test] public void Attacker_IsRejected() => Assert.AreEqual(BuildResult.NotDefender, Validate(role: PlayerRole.Attacker));
        [Test] public void NoRole_IsRejected() => Assert.AreEqual(BuildResult.NotDefender, Validate(role: PlayerRole.None));
        [Test] public void NoDefinition_IsRejected() => Assert.AreEqual(BuildResult.NoTrapSelected, Validate(hasDef: false));
        [Test] public void OutsideZone_IsRejected() => Assert.AreEqual(BuildResult.OutsideBuildZone, Validate(zone: _ => false));
        [Test] public void Occupied_IsRejected() => Assert.AreEqual(BuildResult.Occupied, Validate(occupied: _ => true));
        [Test] public void Wall_IsRejected() => Assert.AreEqual(BuildResult.Blocked, Validate(blocked: _ => true));
        [Test] public void Poor_IsRejected() => Assert.AreEqual(BuildResult.NotEnoughScrap, Validate(scrap: 19));
        [Test] public void ExactScrap_IsOk() => Assert.AreEqual(BuildResult.Ok, Validate(scrap: 20));

        [Test]
        public void MultiCell_OneCellOutsideZone_IsRejected()
        {
            Assert.AreEqual(BuildResult.OutsideBuildZone, Validate(cells: ThreeCells, zone: c => c.x < 6));
        }

        [Test]
        public void MultiCell_OneCellOccupied_IsRejected()
        {
            Assert.AreEqual(BuildResult.Occupied, Validate(cells: ThreeCells, occupied: c => c.x == 4));
        }

        [Test]
        public void ZoneIsCheckedBeforeScrap()
        {
            Assert.AreEqual(BuildResult.OutsideBuildZone, Validate(scrap: 0, zone: _ => false));
        }

        [Test]
        public void Upgrade_Rules()
        {
            Assert.AreEqual(BuildResult.Ok, PlacementRules.ValidateUpgrade(PlayerRole.Defender, true, 1, 3, 15, 15));
            Assert.AreEqual(BuildResult.MaxLevel, PlacementRules.ValidateUpgrade(PlayerRole.Defender, true, 3, 3, 999, 0));
            Assert.AreEqual(BuildResult.NotEnoughScrap, PlacementRules.ValidateUpgrade(PlayerRole.Defender, true, 1, 3, 14, 15));
            Assert.AreEqual(BuildResult.NoTrapHere, PlacementRules.ValidateUpgrade(PlayerRole.Defender, false, 1, 3, 99, 15));
            Assert.AreEqual(BuildResult.NotDefender, PlacementRules.ValidateUpgrade(PlayerRole.Attacker, true, 1, 3, 99, 15));
        }
    }
}
