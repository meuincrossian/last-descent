using System.Collections.Generic;
using LastDescent.Player;
using NUnit.Framework;
using UnityEngine;

namespace LastDescent.Tests.Player
{
    public class ShotPatternTests
    {
        [Test]
        public void SinglePellet_NoJitter_FollowsAim()
        {
            var dirs = new List<Vector2>();
            ShotPattern.Directions(Vector2.up, 1, 30f, 0f, 1, dirs);
            Assert.AreEqual(1, dirs.Count);
            Assert.Less(Vector2.Angle(Vector2.up, dirs[0]), 0.01f);
        }

        [Test]
        public void Pellets_SpreadEvenly_AndAreDeterministic()
        {
            var a = new List<Vector2>();
            var b = new List<Vector2>();
            ShotPattern.Directions(Vector2.right, 5, 40f, 3f, 42, a);
            ShotPattern.Directions(Vector2.right, 5, 40f, 3f, 42, b);
            Assert.AreEqual(5, a.Count);
            for (int i = 0; i < 5; i++) Assert.AreEqual(a[i], b[i]);
            Assert.LessOrEqual(Vector2.Angle(Vector2.right, a[0]), 23.01f);
            Assert.GreaterOrEqual(Vector2.Angle(Vector2.right, a[0]), 16.99f);
        }
    }
}
