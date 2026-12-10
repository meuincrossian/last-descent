using System.Collections.Generic;
using LastDescent.Player;
using NUnit.Framework;
using UnityEngine;

namespace LastDescent.Tests.Player
{
    public class AutoAimSelectorTests
    {
        private static AimCandidate Enemy(float x, float y, bool alive = true) => new(new Vector2(x, y), alive, true);

        [Test]
        public void PicksNearestLivingHostileInRange()
        {
            var list = new List<AimCandidate>
            {
                Enemy(5, 0),
                Enemy(2, 0, alive: false),
                new(new Vector2(1, 0), true, false), // friendly
                Enemy(0, 3),
                Enemy(20, 0),
            };
            Assert.AreEqual(3, AutoAimSelector.SelectTarget(Vector2.zero, list, 8f, null));
        }

        [Test]
        public void SkipsTargetsWithoutLineOfSight()
        {
            var list = new List<AimCandidate> { Enemy(1, 0), Enemy(4, 0) };
            int i = AutoAimSelector.SelectTarget(Vector2.zero, list, 8f, (from, to) => to.x > 2f);
            Assert.AreEqual(1, i);
        }

        [Test]
        public void PriorityTarget_BeatsNearerMinion()
        {
            // A pylon 6 m away must win over a minion standing 1 m away (boss fight objective first).
            var list = new List<AimCandidate> { Enemy(1, 0), new(new Vector2(6, 0), true, true, priority: 1) };
            Assert.AreEqual(1, AutoAimSelector.SelectTarget(Vector2.zero, list, 8f, null));
        }

        [Test]
        public void PriorityTarget_OutOfRange_FallsBackToNearestMinion()
        {
            var list = new List<AimCandidate> { Enemy(2, 0), new(new Vector2(12, 0), true, true, priority: 1) };
            Assert.AreEqual(0, AutoAimSelector.SelectTarget(Vector2.zero, list, 8f, null));
        }

        [Test]
        public void ReturnsMinusOne_WhenNothingInRange()
        {
            var list = new List<AimCandidate> { Enemy(10, 0) };
            Assert.AreEqual(-1, AutoAimSelector.SelectTarget(Vector2.zero, list, 8f, null));
        }

        [Test]
        public void AimDirection_FallsBackToMoveThenFacing()
        {
            Assert.AreEqual(Vector2.up, AutoAimSelector.AimDirection(Vector2.zero, new Vector2(0, 5), Vector2.right, Vector2.left));
            Assert.AreEqual(Vector2.right, AutoAimSelector.AimDirection(Vector2.zero, null, Vector2.right * 0.5f, Vector2.left));
            Assert.AreEqual(Vector2.left, AutoAimSelector.AimDirection(Vector2.zero, null, Vector2.zero, Vector2.left));
        }
    }
}
