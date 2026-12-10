using System.Collections.Generic;
using LastDescent.Player;
using NUnit.Framework;
using UnityEngine;

namespace LastDescent.Tests.Player
{
    public class PotionRulesTests
    {
        [Test]
        public void MaxTwoPotions_ByDefault()
        {
            Assert.AreEqual(2, PotionRules.MaxCarried);
            Assert.IsTrue(PotionRules.CanAdd(0));
            Assert.IsTrue(PotionRules.CanAdd(1));
            Assert.IsFalse(PotionRules.CanAdd(2));
            Assert.IsFalse(PotionRules.IsFull(1));
            Assert.IsTrue(PotionRules.IsFull(2));
        }

        [Test]
        public void CanAdd_RespectsConfiguredMax()
        {
            Assert.IsTrue(PotionRules.CanAdd(0, 1));
            Assert.IsFalse(PotionRules.CanAdd(1, 1));
            Assert.IsTrue(PotionRules.CanAdd(2, 3));
            Assert.IsFalse(PotionRules.CanAdd(0, 0));
        }

        [Test]
        public void CanDrink_OnlyWhenHurtAliveAndHolding()
        {
            Assert.IsTrue(PotionRules.CanDrink(1, 50f, 100f));
            Assert.IsFalse(PotionRules.CanDrink(0, 50f, 100f));
            Assert.IsFalse(PotionRules.CanDrink(1, 100f, 100f));
            Assert.IsFalse(PotionRules.CanDrink(1, 0f, 100f));
        }

        [Test]
        public void HealAmount_ClampedToMissingHp()
        {
            Assert.AreEqual(50f, PotionRules.HealAmount(0.5f, 20f, 100f), 1e-4f);
            Assert.AreEqual(10f, PotionRules.HealAmount(0.5f, 90f, 100f), 1e-4f);
        }
    }
}
