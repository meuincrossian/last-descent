using System.Collections.Generic;
using LastDescent.Boss;
using NUnit.Framework;

namespace LastDescent.Tests.Boss
{
    public class AttackCycleTests
    {
        [Test]
        public void FullLoop_IdleWindupExecuteRecoverIdle()
        {
            var cycle = new AttackCycle();
            var seen = new List<AttackState>();
            cycle.StateChanged += (_, next) => seen.Add(next);

            cycle.StartIdle(1f);
            cycle.Tick(0.5f, 1f);
            Assert.IsFalse(cycle.WantsChoice);
            cycle.Tick(0.5f, 1f);
            Assert.IsTrue(cycle.WantsChoice);

            Assert.IsTrue(cycle.Begin(0.5f, 0.2f, 0.3f));
            cycle.Tick(0.5f, 1f);
            Assert.AreEqual(AttackState.Execute, cycle.State);
            cycle.Tick(0.2f, 1f);
            Assert.AreEqual(AttackState.Recover, cycle.State);
            cycle.Tick(0.3f, 1f);
            Assert.AreEqual(AttackState.Idle, cycle.State);
            CollectionAssert.AreEqual(new[] { AttackState.Idle, AttackState.Windup, AttackState.Execute, AttackState.Recover, AttackState.Idle }, seen);
        }

        [Test]
        public void Begin_OnlyFromIdle()
        {
            var cycle = new AttackCycle();
            cycle.StartIdle(0f);
            Assert.IsTrue(cycle.Begin(1f, 1f, 1f));
            Assert.IsFalse(cycle.Begin(1f, 1f, 1f));
        }

        [Test]
        public void ZeroLengthStates_ChainInOneTick()
        {
            var cycle = new AttackCycle();
            cycle.StartIdle(0f);
            cycle.Begin(0f, 0f, 0f);
            cycle.Tick(0.01f, 2f);
            Assert.AreEqual(AttackState.Idle, cycle.State);
            Assert.AreEqual(2f, cycle.StateDuration, 0.001f);
        }

        [Test]
        public void Abort_ReturnsToIdle()
        {
            var cycle = new AttackCycle();
            cycle.StartIdle(0f);
            cycle.Begin(1f, 1f, 1f);
            cycle.Abort(0.5f);
            Assert.AreEqual(AttackState.Idle, cycle.State);
        }
    }
}
