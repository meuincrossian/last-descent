using System.Collections.Generic;
using LastDescent.Player;
using NUnit.Framework;
using UnityEngine;

namespace LastDescent.Tests.Player
{
    public class FireCooldownTests
    {
        [Test]
        public void Interval_IsInverseOfFireRate()
        {
            Assert.AreEqual(0.25f, FireCooldown.IntervalFor(4f), 1e-5f);
            Assert.AreEqual(0.25f, new FireCooldown(4f).Interval, 1e-5f);
        }

        [Test]
        public void TryFire_BlocksUntilIntervalPassed()
        {
            var cd = new FireCooldown(2f); // 0.5 s
            Assert.IsTrue(cd.TryFire(10.0));
            Assert.IsFalse(cd.TryFire(10.2));
            Assert.IsFalse(cd.TryFire(10.49));
            Assert.IsTrue(cd.TryFire(10.5));
        }

        [Test]
        public void Tolerance_AcceptsSlightlyEarlyShots()
        {
            var cd = new FireCooldown(2f, 0.2f); // accepts 0.1 s early
            Assert.IsTrue(cd.TryFire(0.0));
            Assert.IsFalse(cd.TryFire(0.39));
            Assert.IsTrue(cd.TryFire(0.41));
        }

        [Test]
        public void SustainedRate_MatchesFireRate()
        {
            var cd = new FireCooldown(10f);
            int shots = 0;
            for (double t = 0; t < 1.0 - 1e-9; t += 0.01) if (cd.TryFire(t)) shots++;
            Assert.AreEqual(10, shots);
        }
    }
}
