using LastDescent.Audio;
using LastDescent.CameraSystem;
using LastDescent.Core;
using LastDescent.FX;
using NUnit.Framework;
using UnityEngine;

namespace LastDescent.Tests.Presentation
{
    public class HitStopRulesTests
    {
        private static readonly HitStopThresholds T = HitStopThresholds.Default;

        [Test]
        public void SmallHit_ShortStop() => Assert.AreEqual(T.SmallHitSeconds, HitStopRules.Duration(T, 5f, 100f, false, false, true));

        [Test]
        public void ZeroDamage_NoStop() => Assert.AreEqual(0f, HitStopRules.Duration(T, 0f, 100f, false, false, true));

        [Test]
        public void BigHitAndKill_Stop()
        {
            Assert.AreEqual(T.BigHitSeconds, HitStopRules.Duration(T, 30f, 100f, false, false, true));
            Assert.AreEqual(T.BigHitSeconds, HitStopRules.Duration(T, 5f, 100f, true, false, true));
            Assert.AreEqual(T.KillSeconds, HitStopRules.Duration(T, 1f, 100f, false, true, true));
        }

        [Test]
        public void OtherPlayersHits_NoStop() => Assert.AreEqual(0f, HitStopRules.Duration(T, 90f, 100f, true, true, false));
    }
}
