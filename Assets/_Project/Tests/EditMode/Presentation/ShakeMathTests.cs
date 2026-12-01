using LastDescent.Audio;
using LastDescent.CameraSystem;
using LastDescent.Core;
using LastDescent.FX;
using NUnit.Framework;
using UnityEngine;

namespace LastDescent.Tests.Presentation
{
    public class ShakeMathTests
    {
        [Test]
        public void Attenuate_AtSource_ReturnsFullStrength() => Assert.AreEqual(0.8f, ShakeMath.Attenuate(0.8f, 0f, 10f), 1e-5f);

        [Test]
        public void Attenuate_AtOrBeyondRadius_ReturnsZero()
        {
            Assert.AreEqual(0f, ShakeMath.Attenuate(1f, 10f, 10f), 1e-5f);
            Assert.AreEqual(0f, ShakeMath.Attenuate(1f, 25f, 10f), 1e-5f);
        }

        [Test]
        public void Attenuate_HalfRadius_IsQuadratic() => Assert.AreEqual(0.25f, ShakeMath.Attenuate(1f, 5f, 10f), 1e-5f);

        [Test]
        public void Attenuate_ClampsStrength_AndZeroRadiusDisablesFalloff()
        {
            Assert.AreEqual(1f, ShakeMath.Attenuate(3f, 0f, 10f), 1e-5f);
            Assert.AreEqual(0.5f, ShakeMath.Attenuate(0.5f, 100f, 0f), 1e-5f);
        }

        [Test]
        public void Force_IsMonotonic_AndCapped()
        {
            Assert.AreEqual(0f, ShakeMath.Force(0f, 1f), 1e-5f);
            Assert.Less(ShakeMath.Force(0.3f, 1f), ShakeMath.Force(0.6f, 1f));
            Assert.AreEqual(0.5f, ShakeMath.Force(1f, 0.5f), 1e-5f);
        }
    }
}
