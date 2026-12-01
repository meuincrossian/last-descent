using LastDescent.Bot;
using LastDescent.Core;
using NUnit.Framework;

namespace LastDescent.Tests.Bot
{
    public class BotStateMachineTests
    {
        private static readonly BotThresholds T = BotThresholds.Default;

        private static BotPerception Base() => new()
        {
            TimeAlive = 10f,
            Phase = RoundPhase.Round1Easy,
            Role = PlayerRole.None,
            SelfAlive = true,
            HasPartner = true,
            NearestEnemyDistance = float.MaxValue,
        };

        private static BotState Decide(BotPerception p) => BotStateMachine.Decide(p, T);

        [Test]
        public void BeforeStartDelay_IsIdle()
        {
            var p = Base(); p.TimeAlive = T.StartDelay - 0.1f; p.NearestEnemyDistance = 1f;
            Assert.AreEqual(BotState.Idle, Decide(p));
        }

        [Test]
        public void AfterStartDelay_FollowsPartner()
        {
            var p = Base(); p.TimeAlive = T.StartDelay + 0.1f;
            Assert.AreEqual(BotState.Follow, Decide(p));
        }

        [Test]
        public void Dead_IsIdle()
        {
            var p = Base(); p.SelfAlive = false;
            Assert.AreEqual(BotState.Idle, Decide(p));
        }

        [Test]
        public void Together_EnemyInAggro_Fights()
        {
            var p = Base(); p.NearestEnemyDistance = T.AggroRadius - 0.5f;
            Assert.AreEqual(BotState.Fight, Decide(p));
        }

        [Test]
        public void Together_ChestNear_DoesNotLoot()
        {
            var p = Base(); p.InteractableNear = true; p.Phase = RoundPhase.Trader;
            Assert.AreEqual(BotState.Follow, Decide(p));
        }

        [Test]
        public void RunOver_IsIdle()
        {
            var p = Base(); p.Phase = RoundPhase.Victory; p.NearestEnemyDistance = 1f;
            Assert.AreEqual(BotState.Idle, Decide(p));
        }

        [Test]
        public void Defender_InZone_BuildsWhenItCan()
        {
            var p = Base(); p.Phase = RoundPhase.Round2Medium; p.Role = PlayerRole.Defender;
            p.HasActiveZone = true; p.CanBuild = true; p.HasTrapCell = true;
            Assert.AreEqual(BotState.BuildTraps, Decide(p));
        }

        [Test]
        public void Defender_NoScrap_Defends()
        {
            var p = Base(); p.Phase = RoundPhase.Round2Medium; p.Role = PlayerRole.Defender;
            p.HasActiveZone = true; p.CanBuild = false; p.HasTrapCell = true;
            Assert.AreEqual(BotState.Defend, Decide(p));
        }

        [Test]
        public void Defender_EnemyClose_FightsInsteadOfBuilding()
        {
            var p = Base(); p.Phase = RoundPhase.Round3Hard; p.Role = PlayerRole.Defender;
            p.HasActiveZone = true; p.CanBuild = true; p.HasTrapCell = true;
            p.NearestEnemyDistance = T.DefendFightRadius - 0.1f;
            Assert.AreEqual(BotState.Fight, Decide(p));
        }

        [Test]
        public void Attacker_EnemyTooClose_Kites()
        {
            var p = Base(); p.Phase = RoundPhase.Round2Medium; p.Role = PlayerRole.Attacker;
            p.NearestEnemyDistance = T.KiteDistance - 0.1f;
            Assert.AreEqual(BotState.Kite, Decide(p));
        }

        [Test]
        public void Attacker_ChestAndNoEnemy_Loots()
        {
            var p = Base(); p.Phase = RoundPhase.Round2Medium; p.Role = PlayerRole.Attacker; p.InteractableNear = true;
            Assert.AreEqual(BotState.Loot, Decide(p));
        }

        [Test]
        public void Attacker_EnemyAtRange_Pushes()
        {
            var p = Base(); p.Phase = RoundPhase.Round3Hard; p.Role = PlayerRole.Attacker; p.InteractableNear = true;
            p.NearestEnemyDistance = T.AggroRadius - 1f;
            Assert.AreEqual(BotState.Push, Decide(p));
        }

        [Test]
        public void Boss_PartnerDowned_Revives()
        {
            var p = Base(); p.Phase = RoundPhase.Round4Boss; p.Role = PlayerRole.Defender;
            p.PartnerDowned = true; p.PylonVisible = true; p.BossVisible = true;
            Assert.AreEqual(BotState.Revive, Decide(p));
        }

        [Test]
        public void Boss_Defender_PrefersPylon()
        {
            var p = Base(); p.Phase = RoundPhase.Round4Boss; p.Role = PlayerRole.Defender;
            p.PylonVisible = true; p.BossVisible = true;
            Assert.AreEqual(BotState.AttackPylon, Decide(p));
        }

        [Test]
        public void Boss_Attacker_AttacksBoss()
        {
            var p = Base(); p.Phase = RoundPhase.Round4Boss; p.Role = PlayerRole.Attacker;
            p.PylonVisible = true; p.BossVisible = true;
            Assert.AreEqual(BotState.AttackBoss, Decide(p));
        }

        [Test]
        public void Tick_ReportsChangesOnlyOnce()
        {
            var fsm = new BotStateMachine(T);
            var p = Base();
            Assert.IsTrue(fsm.Tick(p));
            Assert.AreEqual(BotState.Follow, fsm.Current);
            Assert.IsFalse(fsm.Tick(p));
            p.NearestEnemyDistance = 1f;
            Assert.IsTrue(fsm.Tick(p));
            Assert.AreEqual(BotState.Fight, fsm.Current);
        }
    }
}
