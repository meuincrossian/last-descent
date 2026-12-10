using System.Collections.Generic;
using LastDescent.Core;
using LastDescent.Flow;
using NUnit.Framework;

namespace LastDescent.Tests.Flow
{
    public class PhaseTableTests
    {
        private static readonly RoundPhase[] HappyPath =
        {
            RoundPhase.Lobby, RoundPhase.Round1Easy, RoundPhase.RoleSplit, RoundPhase.Round2Medium, RoundPhase.Round3Hard,
            RoundPhase.Reunion, RoundPhase.Trader, RoundPhase.BossVestibule, RoundPhase.Round4Boss, RoundPhase.Victory,
        };

        [Test]
        public void Next_FollowsTheRunOrder()
        {
            for (int i = 0; i < HappyPath.Length - 1; i++)
            {
                Assert.AreEqual(HappyPath[i + 1], PhaseTable.Next(HappyPath[i]), $"after {HappyPath[i]}");
                Assert.IsTrue(PhaseTable.CanTransition(HappyPath[i], HappyPath[i + 1]));
            }
        }

        [Test]
        public void CanTransition_RejectsSkipsAndGoingBack()
        {
            Assert.IsFalse(PhaseTable.CanTransition(RoundPhase.Lobby, RoundPhase.Round2Medium));
            Assert.IsFalse(PhaseTable.CanTransition(RoundPhase.Round3Hard, RoundPhase.Round2Medium));
            Assert.IsFalse(PhaseTable.CanTransition(RoundPhase.Trader, RoundPhase.Round4Boss));
            Assert.IsFalse(PhaseTable.CanTransition(RoundPhase.Trader, RoundPhase.Trader));
        }

        [Test]
        public void Defeat_ReachableFromEveryNonTerminalPhase()
        {
            foreach (var p in HappyPath)
                Assert.AreEqual(!PhaseTable.IsTerminal(p), PhaseTable.CanTransition(p, RoundPhase.Defeat), p.ToString());
            Assert.IsFalse(PhaseTable.CanTransition(RoundPhase.Defeat, RoundPhase.Defeat));
        }

        [Test]
        public void TerminalPhases_RestartAtLobby()
        {
            Assert.AreEqual(RoundPhase.Lobby, PhaseTable.Next(RoundPhase.Victory));
            Assert.AreEqual(RoundPhase.Lobby, PhaseTable.Next(RoundPhase.Defeat));
            Assert.IsTrue(PhaseTable.CanTransition(RoundPhase.Defeat, RoundPhase.Lobby));
        }

        [Test]
        public void SeparatedPhases_AreRounds2And3Only()
        {
            foreach (var p in HappyPath)
                Assert.AreEqual(p == RoundPhase.Round2Medium || p == RoundPhase.Round3Hard, PhaseTable.IsSeparated(p), p.ToString());
        }
    }
}
