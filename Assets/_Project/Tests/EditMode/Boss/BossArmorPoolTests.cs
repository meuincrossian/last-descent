using LastDescent.Boss;
using NUnit.Framework;

namespace LastDescent.Tests.Boss
{
    public class BossArmorPoolTests
    {
        private const float PerPylon = 100f;
        private static BossArmorPool NewPool() { var p = new BossArmorPool(4); p.Activate(PerPylon); return p; }

        [Test]
        public void Activate_AllPylons_FullArmor()
        {
            var pool = NewPool();
            Assert.AreEqual(4, pool.ActiveCount);
            Assert.AreEqual(400f, pool.Current, 0.001f);
            Assert.AreEqual(1f, pool.Fraction, 0.001f);
        }

        [Test]
        public void Absorb_LessThanArmor_NothingLeaksToHealth()
        {
            var pool = NewPool();
            Assert.AreEqual(0f, pool.Absorb(80f), 0.001f);
            Assert.AreEqual(320f, pool.Current, 0.001f);
            for (int i = 0; i < 4; i++) Assert.AreEqual(80f, pool.SlotCurrent(i), 0.001f, "damage spreads evenly");
        }

        [Test]
        public void Absorb_MoreThanArmor_ReturnsOverflow()
        {
            var pool = NewPool();
            Assert.AreEqual(50f, pool.Absorb(450f), 0.001f);
            Assert.AreEqual(0f, pool.Current, 0.001f);
        }

        [Test]
        public void RemovePylon_DropsItsQuarter()
        {
            var pool = NewPool();
            Assert.IsTrue(pool.Remove(2));
            Assert.AreEqual(3, pool.ActiveCount);
            Assert.AreEqual(300f, pool.Current, 0.001f);
            Assert.AreEqual(0.75f, pool.Fraction, 0.001f);
            Assert.IsFalse(pool.Remove(2), "second removal is a no-op");
        }

        [Test]
        public void RemoveAllPylons_DamageGoesStraightThrough()
        {
            var pool = NewPool();
            for (int i = 0; i < 4; i++) pool.Remove(i);
            Assert.AreEqual(0f, pool.Fraction, 0.001f);
            Assert.AreEqual(60f, pool.Absorb(60f), 0.001f);
        }

        [Test]
        public void Absorb_UnevenSlices_DrainsRemainingSlices()
        {
            var pool = NewPool();
            pool.Remove(0);
            pool.Absorb(270f);            // 90 from each of the 3 remaining
            Assert.AreEqual(30f, pool.Current, 0.001f);
            Assert.AreEqual(0f, pool.Absorb(30f), 0.001f);
            Assert.AreEqual(0f, pool.Current, 0.001f);
        }

        [Test]
        public void RaiseMax_OnlyStandingPylonsGainArmor()
        {
            var pool = NewPool();
            pool.Remove(1);
            pool.RaiseMax(100f, refill: false);
            Assert.AreEqual(600f, pool.Current, 0.001f);
            Assert.AreEqual(800f, pool.ReferenceMax, 0.001f);
            Assert.AreEqual(0.75f, pool.Fraction, 0.001f);
        }

        [Test]
        public void Tick_RegeneratesOnlyAfterDelay()
        {
            var pool = NewPool();
            pool.Absorb(200f);
            Assert.IsFalse(pool.Tick(1f, 10f, 2f));
            Assert.AreEqual(200f, pool.Current, 0.001f);
            Assert.IsTrue(pool.Tick(1.5f, 10f, 2f));   // 2.5 s since hit: regen 1.5 s * 10 * 4 slots
            Assert.AreEqual(260f, pool.Current, 0.001f);
        }

        [Test]
        public void Tick_RemovedPylonNeverRegenerates()
        {
            var pool = NewPool();
            pool.Remove(3);
            pool.Tick(100f, 10f, 0f);
            Assert.AreEqual(0f, pool.SlotCurrent(3), 0.001f);
            Assert.AreEqual(300f, pool.Current, 0.001f);
        }

        [Test]
        public void PhaseFor_UsesThreshold()
        {
            Assert.AreEqual(1, BossDefinition.PhaseFor(0.51f, 0.5f));
            Assert.AreEqual(2, BossDefinition.PhaseFor(0.5f, 0.5f));
            Assert.AreEqual(2, BossDefinition.PhaseFor(0.1f, 0.5f));
        }
    }
}
