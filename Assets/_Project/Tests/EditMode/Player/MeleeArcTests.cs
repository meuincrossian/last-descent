using System.Collections.Generic;
using LastDescent.Player;
using NUnit.Framework;
using UnityEngine;

namespace LastDescent.Tests.Player
{
    public class MeleeArcTests
    {
        [Test]
        public void InsideArcAndRadius()
        {
            Assert.IsTrue(MeleeArc.Contains(Vector2.zero, Vector2.right, 2f, 90f, new Vector2(1f, 0.5f)));
            Assert.IsFalse(MeleeArc.Contains(Vector2.zero, Vector2.right, 2f, 90f, new Vector2(0f, 1f)));
            Assert.IsFalse(MeleeArc.Contains(Vector2.zero, Vector2.right, 2f, 90f, new Vector2(3f, 0f)));
        }
    }
}
