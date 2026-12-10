using LastDescent.Bot;
using NUnit.Framework;
using UnityEngine;

namespace LastDescent.Tests.Bot
{
    public class BreadcrumbTrailTests
    {
        [Test]
        public void PositionAgo_ReturnsWherePartnerWasAboutDelayAgo()
        {
            var trail = new BreadcrumbTrail(0.5f, 5f);
            for (int i = 0; i <= 10; i++) trail.Record(i * 0.5f, new Vector2(i, 0f)); // t = 0..5, x = 0..10
            Assert.AreEqual(new Vector2(4f, 0f), trail.PositionAgo(5f, 3f, Vector2.zero)); // t = 2
        }

        [Test]
        public void PositionAgo_Empty_ReturnsFallback() =>
            Assert.AreEqual(Vector2.one, new BreadcrumbTrail(0.2f, 3f).PositionAgo(1f, 3f, Vector2.one));

        [Test]
        public void Record_IgnoresPointsFasterThanInterval()
        {
            var trail = new BreadcrumbTrail(1f, 10f);
            trail.Record(0f, Vector2.zero);
            trail.Record(0.5f, Vector2.one);
            Assert.AreEqual(1, trail.Count);
        }

        [Test]
        public void Record_DropsOldPoints()
        {
            var trail = new BreadcrumbTrail(1f, 2f);
            for (int i = 0; i < 10; i++) trail.Record(i, Vector2.zero);
            Assert.LessOrEqual(trail.Count, 3);
        }
    }
}
