using LastDescent.Audio;
using LastDescent.CameraSystem;
using LastDescent.Core;
using LastDescent.FX;
using NUnit.Framework;
using UnityEngine;

namespace LastDescent.Tests.Presentation
{
    public class MusicPhaseMapTests
    {
        [TestCase(RoundPhase.Lobby, MusicTrack.Lobby)]
        [TestCase(RoundPhase.Round1Easy, MusicTrack.Combat)]
        [TestCase(RoundPhase.RoleSplit, MusicTrack.Tension)]
        [TestCase(RoundPhase.Round3Hard, MusicTrack.Combat)]
        [TestCase(RoundPhase.Trader, MusicTrack.Calm)]
        [TestCase(RoundPhase.BossVestibule, MusicTrack.Tension)]
        [TestCase(RoundPhase.Round4Boss, MusicTrack.Boss)]
        [TestCase(RoundPhase.Victory, MusicTrack.Victory)]
        [TestCase(RoundPhase.Defeat, MusicTrack.Defeat)]
        public void TrackFor_MapsPhase(RoundPhase phase, MusicTrack expected) => Assert.AreEqual(expected, MusicPhaseMap.TrackFor(phase));

        [Test]
        public void TrackFor_EveryPhaseHasAMood()
        {
            foreach (RoundPhase p in System.Enum.GetValues(typeof(RoundPhase)))
                Assert.AreNotEqual(MusicTrack.None, MusicPhaseMap.TrackFor(p), p.ToString());
        }
    }
}
