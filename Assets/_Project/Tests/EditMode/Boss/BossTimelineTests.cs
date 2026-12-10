using System.Linq;
using LastDescent.Boss;
using NUnit.Framework;

namespace LastDescent.Tests.Boss
{
    public class BossTimelineTests
    {
        private const float First = 10f;
        private const float Escalate = 30f;

        [Test]
        public void NothingFiresBeforeTenSeconds()
        {
            var t = new BossTimeline(First, Escalate);
            Assert.IsEmpty(t.Advance(9.99f));
            Assert.IsFalse(t.HasFired(BossCue.FirstSpawns));
        }

        [Test]
        public void FirstSpawnsAtTen_EscalationAtThirty_EachOnce()
        {
            var t = new BossTimeline(First, Escalate);
            CollectionAssert.AreEqual(new[] { BossCue.FirstSpawns }, t.Advance(10f).ToArray());
            Assert.IsEmpty(t.Advance(19.9f));
            CollectionAssert.AreEqual(new[] { BossCue.Escalation }, t.Advance(0.2f).ToArray());
            Assert.IsEmpty(t.Advance(100f));
        }

        [Test]
        public void SmallSteps_FireAtTheRightFrame()
        {
            var t = new BossTimeline(First, Escalate);
            int firstFrame = -1, escalateFrame = -1;
            for (int frame = 1; frame <= 40 * 50; frame++)
            {
                foreach (var cue in t.Advance(0.02f))
                {
                    if (cue == BossCue.FirstSpawns) firstFrame = frame;
                    if (cue == BossCue.Escalation) escalateFrame = frame;
                }
            }
            Assert.That(firstFrame * 0.02f, Is.EqualTo(10f).Within(0.021f));
            Assert.That(escalateFrame * 0.02f, Is.EqualTo(30f).Within(0.021f));
        }

        [Test]
        public void BigStep_FiresBothInOrder()
        {
            var t = new BossTimeline(First, Escalate, 60f);
            CollectionAssert.AreEqual(new[] { BossCue.FirstSpawns, BossCue.Escalation }, t.Advance(45f).ToArray());
            CollectionAssert.AreEqual(new[] { BossCue.Enrage }, t.Advance(15f).ToArray());
        }

        [Test]
        public void InfiniteEnrage_NeverFires()
        {
            var t = new BossTimeline(First, Escalate);
            t.Advance(10000f);
            Assert.IsFalse(t.HasFired(BossCue.Enrage));
        }

        [Test]
        public void Reset_StartsOver()
        {
            var t = new BossTimeline(First, Escalate);
            t.Advance(31f);
            t.Reset();
            Assert.AreEqual(0f, t.Elapsed);
            CollectionAssert.AreEqual(new[] { BossCue.FirstSpawns }, t.Advance(10f).ToArray());
        }
    }
}
