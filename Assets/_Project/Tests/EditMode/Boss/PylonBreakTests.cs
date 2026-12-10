using LastDescent.Boss;
using NUnit.Framework;

namespace LastDescent.Tests.Boss
{
    /// <summary>Every 25% of boss HP lost breaks one more pylon.</summary>
    public class PylonBreakTests
    {
        [TestCase(1f, 0)]
        [TestCase(0.76f, 0)]
        [TestCase(0.75f, 1)]
        [TestCase(0.5f, 2)]
        [TestCase(0.26f, 2)]
        [TestCase(0.25f, 3)]
        [TestCase(0f, 4)]
        public void PylonsBrokenAt_QuarterSteps(float healthFraction, int expected)
        {
            Assert.AreEqual(expected, BossDefinition.PylonsBrokenAt(healthFraction, 0.25f, 4));
        }

        [Test]
        public void PylonsBrokenAt_StepZero_BreaksNone()
        {
            Assert.AreEqual(0, BossDefinition.PylonsBrokenAt(0.1f, 0f, 4));
        }

        [Test]
        public void PylonsBrokenAt_NeverMoreThanPylons()
        {
            Assert.AreEqual(2, BossDefinition.PylonsBrokenAt(0f, 0.25f, 2));
        }
    }
}
