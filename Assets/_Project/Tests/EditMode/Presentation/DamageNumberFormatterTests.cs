using LastDescent.Audio;
using LastDescent.CameraSystem;
using LastDescent.Core;
using LastDescent.FX;
using NUnit.Framework;
using UnityEngine;

namespace LastDescent.Tests.Presentation
{
    public class DamageNumberFormatterTests
    {
        [Test]
        public void Format_RoundsToWholeNumber() => Assert.AreEqual("13", DamageNumberFormatter.Format(12.6f, DamageNumberKind.Normal));

        [Test]
        public void Format_TinyPositiveDamage_ShowsOne() => Assert.AreEqual("1", DamageNumberFormatter.Format(0.2f, DamageNumberKind.Normal));

        [Test]
        public void Format_CritAndHeal_Decorated()
        {
            Assert.AreEqual("40!", DamageNumberFormatter.Format(40f, DamageNumberKind.Critical));
            Assert.AreEqual("+5", DamageNumberFormatter.Format(5f, DamageNumberKind.Heal));
        }

        [Test]
        public void Format_ZeroOrNegative_IsEmpty()
        {
            Assert.AreEqual(string.Empty, DamageNumberFormatter.Format(0f, DamageNumberKind.Normal));
            Assert.AreEqual(string.Empty, DamageNumberFormatter.Format(-3f, DamageNumberKind.Normal));
        }

        [Test]
        public void Scale_OnlyCritsAreBigger()
        {
            Assert.AreEqual(1.5f, DamageNumberFormatter.Scale(DamageNumberKind.Critical, 1.5f), 1e-5f);
            Assert.AreEqual(1f, DamageNumberFormatter.Scale(DamageNumberKind.Normal, 1.5f), 1e-5f);
        }
    }
}
