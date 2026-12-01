using System.Collections.Generic;
using LastDescent.Core;
using LastDescent.Flow;
using NUnit.Framework;

namespace LastDescent.Tests.Flow
{
    public class SurvivalTests
    {
        [Test]
        public void Death_InNormalPhases_IsDefeat()
        {
            foreach (var p in new[] { RoundPhase.Lobby, RoundPhase.Round1Easy, RoundPhase.Round2Medium, RoundPhase.Round3Hard, RoundPhase.Trader, RoundPhase.BossVestibule })
                Assert.AreEqual(DeathOutcome.Defeat, SurvivalRules.OnPlayerDied(p), p.ToString());
        }

        [Test]
        public void Death_InBossRoom_Downs()
        {
            Assert.AreEqual(DeathOutcome.Downed, SurvivalRules.OnPlayerDied(RoundPhase.Round4Boss));
            Assert.AreEqual(DeathOutcome.Ignore, SurvivalRules.OnPlayerDied(RoundPhase.Victory));
            Assert.AreEqual(DeathOutcome.Ignore, SurvivalRules.OnPlayerDied(RoundPhase.Defeat));
        }

        [Test]
        public void TeamWipe_WhenEveryoneIsDown()
        {
            Assert.IsFalse(SurvivalRules.IsTeamWiped(2, 1));
            Assert.IsTrue(SurvivalRules.IsTeamWiped(2, 2));
            Assert.IsFalse(SurvivalRules.IsTeamWiped(0, 0));
        }

        [Test]
        public void Revive_CompletesAfterFullDuration()
        {
            var t = new ReviveTimer(5f);
            Assert.AreEqual(ReviveState.Idle, t.Tick(1f, false));
            for (int i = 0; i < 4; i++) Assert.AreEqual(ReviveState.Reviving, t.Tick(1f, true));
            Assert.AreEqual(0.8f, t.Progress, 1e-4f);
            Assert.AreEqual(ReviveState.Completed, t.Tick(1f, true));
            Assert.IsTrue(t.IsDone);
        }

        [Test]
        public void Revive_LeavingRangeResetsProgress()
        {
            var t = new ReviveTimer(5f);
            t.Tick(3f, true);
            Assert.AreEqual(ReviveState.Cancelled, t.Tick(0.1f, false));
            Assert.AreEqual(0f, t.Progress);
            Assert.AreEqual(ReviveState.Reviving, t.Tick(4.9f, true));
        }
    }
}
