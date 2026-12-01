using System.Collections.Generic;
using LastDescent.Player;
using NUnit.Framework;
using UnityEngine;

namespace LastDescent.Tests.Player
{
    public class EnergyRulesTests
    {
        [Test]
        public void FreeWeapon_AlwaysAffordable()
        {
            Assert.IsTrue(EnergyRules.CanAfford(0, 0));
            Assert.AreEqual(int.MaxValue, EnergyRules.ShotsLeft(0, 0));
        }

        [Test]
        public void Spend_OnlyWhenAffordable()
        {
            Assert.AreEqual(7, EnergyRules.Spend(10, 3));
            Assert.AreEqual(2, EnergyRules.Spend(2, 3));
            Assert.IsFalse(EnergyRules.CanAfford(2, 3));
        }

        [Test]
        public void Add_ClampsToMax()
        {
            Assert.AreEqual(200, EnergyRules.Add(190, 15, 200));
            Assert.AreEqual(0, EnergyRules.Add(5, -10, 200));
        }

        [Test]
        public void ShotsLeft_IntegerDivision()
        {
            Assert.AreEqual(3, EnergyRules.ShotsLeft(10, 3));
        }
    }
}
