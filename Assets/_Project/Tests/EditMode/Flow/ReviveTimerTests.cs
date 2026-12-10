using LastDescent.Flow;
using NUnit.Framework;

namespace LastDescent.Tests.Flow
{
    public class ReviveTimerTests
    {
        [Test]
        public void SecondsLeft_CountsDownWhileReviving()
        {
            var t = new ReviveTimer(5f);
            t.Tick(1.5f, true);
            Assert.AreEqual(3.5f, t.SecondsLeft, 1e-4f);
        }

        [Test]
        public void Cancel_WhileReviving_ResetsProgressAndReportsLoss()
        {
            var t = new ReviveTimer(5f);
            t.Tick(3f, true);
            Assert.IsTrue(t.Cancel());
            Assert.AreEqual(0f, t.Progress);
            Assert.IsTrue(t.IsBlocked);
        }

        [Test]
        public void Cancel_StayingInRange_DoesNotRestart()
        {
            var t = new ReviveTimer(5f);
            t.Tick(1f, true);
            t.Cancel();
            for (int i = 0; i < 10; i++) Assert.AreEqual(ReviveState.Idle, t.Tick(1f, true));
            Assert.AreEqual(0f, t.Progress);
            Assert.IsFalse(t.IsDone);
        }

        [Test]
        public void Cancel_StepOutAndBackIn_Restarts()
        {
            var t = new ReviveTimer(5f);
            t.Tick(1f, true);
            t.Cancel();
            Assert.AreEqual(ReviveState.Idle, t.Tick(0.1f, false));
            Assert.IsFalse(t.IsBlocked);
            Assert.AreEqual(ReviveState.Reviving, t.Tick(1f, true));
            Assert.AreEqual(0.2f, t.Progress, 1e-4f);
        }

        [Test]
        public void Cancel_AfterDone_HasNoEffect()
        {
            var t = new ReviveTimer(1f);
            t.Tick(1f, true);
            Assert.IsFalse(t.Cancel());
            Assert.IsTrue(t.IsDone);
            Assert.IsFalse(t.IsBlocked);
        }

        [Test]
        public void Reset_ClearsBlock()
        {
            var t = new ReviveTimer(5f);
            t.Tick(1f, true);
            t.Cancel();
            t.Reset();
            Assert.AreEqual(ReviveState.Reviving, t.Tick(1f, true));
        }
    }
}
