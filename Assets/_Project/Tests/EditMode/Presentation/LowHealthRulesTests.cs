using LastDescent.Audio;
using LastDescent.CameraSystem;
using LastDescent.Core;
using LastDescent.FX;
using NUnit.Framework;
using UnityEngine;

namespace LastDescent.Tests.Presentation
{
    public class LowHealthRulesTests
    {
        [Test]
        public void Update_BelowThreshold_IsLow() => Assert.IsTrue(new LowHealthRules(0.3f).Update(0.29f, true));

        [Test]
        public void Update_AtThreshold_IsNotLow() => Assert.IsFalse(new LowHealthRules(0.3f).Update(0.3f, true));

        [Test]
        public void Update_Hysteresis_KeepsLowUntilMargin()
        {
            var r = new LowHealthRules(0.3f, 0.05f);
            r.Update(0.2f, true);
            Assert.IsTrue(r.Update(0.32f, true));
            Assert.IsFalse(r.Update(0.36f, true));
        }

        [Test]
        public void Update_DeadOrZero_IsNotLow()
        {
            var r = new LowHealthRules(0.3f);
            r.Update(0.1f, true);
            Assert.IsFalse(r.Update(0.1f, false));
            Assert.IsFalse(r.Update(0f, true));
        }

        [Test]
        public void PulseWeight_ZeroWhenHealthy_InRangeWhenLow()
        {
            var r = new LowHealthRules(0.3f);
            r.Update(0.8f, true);
            Assert.AreEqual(0f, r.PulseWeight(0.8f, 1f));
            r.Update(0.1f, true);
            for (float t = 0f; t < 3f; t += 0.37f)
            {
                float w = r.PulseWeight(0.1f, t);
                Assert.That(w, Is.InRange(0.01f, 1f));
            }
        }
    }
}
