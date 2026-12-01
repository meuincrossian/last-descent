using System.Collections.Generic;
using LastDescent.Core;
using LastDescent.Traps;
using NUnit.Framework;
using UnityEngine;

namespace LastDescent.Tests.Traps
{
    public class TrapMotionTests
    {
        [Test]
        public void SpikeExtension_Cycle()
        {
            Assert.AreEqual(0f, TrapMotion.SpikeExtension(0f, 2.2f, 0.9f, 0.12f), 1e-4f);
            Assert.AreEqual(0.5f, TrapMotion.SpikeExtension(0.06f, 2.2f, 0.9f, 0.12f), 1e-4f);
            Assert.AreEqual(1f, TrapMotion.SpikeExtension(0.5f, 2.2f, 0.9f, 0.12f), 1e-4f);
            Assert.AreEqual(0f, TrapMotion.SpikeExtension(1.5f, 2.2f, 0.9f, 0.12f), 1e-4f);
            Assert.AreEqual(1f, TrapMotion.SpikeExtension(2.2f + 0.5f, 2.2f, 0.9f, 0.12f), 1e-4f, "repeats each period");
        }

        [Test]
        public void SawOffset_StaysOnRail()
        {
            for (float t = 0f; t < 5f; t += 0.07f)
            {
                float x = TrapMotion.SawOffset(t, 2.4f, 3f);
                Assert.LessOrEqual(Mathf.Abs(x), 1f + 1e-4f);
            }
            Assert.AreEqual(-1f, TrapMotion.SawOffset(0f, 2.4f, 3f), 1e-4f);
            Assert.AreEqual(0f, TrapMotion.SawOffset(1f, 2.4f, 1f), 1e-4f, "a 1-cell rail does not move");
        }
    }
}
