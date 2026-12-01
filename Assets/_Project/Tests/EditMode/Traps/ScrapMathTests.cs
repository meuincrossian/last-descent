using System.Collections.Generic;
using LastDescent.Core;
using LastDescent.Traps;
using NUnit.Framework;
using UnityEngine;

namespace LastDescent.Tests.Traps
{
    public class ScrapMathTests
    {
        private const float Base = 0.75f, Step = 0.25f;

        [Test]
        public void UpgradeCost_FollowsLinearCurve()
        {
            Assert.AreEqual(15, ScrapMath.UpgradeCost(20, 1, Base, Step)); // 20 × 0.75
            Assert.AreEqual(20, ScrapMath.UpgradeCost(20, 2, Base, Step)); // 20 × 1.00
            Assert.AreEqual(25, ScrapMath.UpgradeCost(20, 3, Base, Step)); // 20 × 1.25
        }

        [Test]
        public void UpgradeCost_InvalidLevel_IsZero()
        {
            Assert.AreEqual(0, ScrapMath.UpgradeCost(20, 0, Base, Step));
            Assert.AreEqual(0, ScrapMath.UpgradeCost(0, 1, Base, Step));
        }

        [Test]
        public void TotalInvested_SumsBuildAndUpgrades()
        {
            Assert.AreEqual(20, ScrapMath.TotalInvested(20, 1, Base, Step));
            Assert.AreEqual(35, ScrapMath.TotalInvested(20, 2, Base, Step));
            Assert.AreEqual(55, ScrapMath.TotalInvested(20, 3, Base, Step));
        }

        [Test]
        public void Refund_FloorsAndClamps()
        {
            Assert.AreEqual(10, ScrapMath.Refund(20, 0.5f));
            Assert.AreEqual(17, ScrapMath.Refund(35, 0.5f)); // 17.5 → 17
            Assert.AreEqual(0, ScrapMath.Refund(35, -1f));
            Assert.AreEqual(35, ScrapMath.Refund(35, 2f));
            Assert.AreEqual(0, ScrapMath.Refund(-5, 0.5f));
        }
    }
}
