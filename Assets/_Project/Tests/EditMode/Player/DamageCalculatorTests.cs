using System.Collections.Generic;
using LastDescent.Player;
using NUnit.Framework;
using UnityEngine;

namespace LastDescent.Tests.Player
{
    public class DamageCalculatorTests
    {
        [Test]
        public void NoCrit_WhenRollAboveChance()
        {
            var r = DamageCalculator.Roll(10f, 0.25f, 2f, 0.5f);
            Assert.IsFalse(r.IsCritical);
            Assert.AreEqual(10f, r.Amount, 1e-5f);
        }

        [Test]
        public void Crit_MultipliesDamage()
        {
            var r = DamageCalculator.Roll(10f, 0.25f, 2f, 0.1f);
            Assert.IsTrue(r.IsCritical);
            Assert.AreEqual(20f, r.Amount, 1e-5f);
        }

        [Test]
        public void ZeroChance_NeverCrits_AndNegativeDamageClamped()
        {
            Assert.IsFalse(DamageCalculator.Roll(10f, 0f, 2f, 0f).IsCritical);
            Assert.AreEqual(0f, DamageCalculator.Roll(-5f, 0f, 2f, 0.5f).Amount);
        }
    }
}
