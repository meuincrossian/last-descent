using LastDescent.Audio;
using LastDescent.CameraSystem;
using LastDescent.Core;
using LastDescent.FX;
using NUnit.Framework;
using UnityEngine;

namespace LastDescent.Tests.Presentation
{
    public class CameraLogicTests
    {
        [Test]
        public void ZoneTracker_LastEnteredWins_ExitFallsBack()
        {
            var t = new ConfinerZoneTracker<string>();
            Assert.IsTrue(t.Enter("room1"));
            Assert.IsTrue(t.Enter("corridor1"));
            Assert.AreEqual("corridor1", t.Current);
            Assert.IsTrue(t.Exit("corridor1"));
            Assert.AreEqual("room1", t.Current);
        }

        [Test]
        public void ZoneTracker_LeavingAll_KeepsLast()
        {
            var t = new ConfinerZoneTracker<string>();
            t.Enter("room1");
            Assert.IsFalse(t.Exit("room1"));
            Assert.AreEqual("room1", t.Current);
        }

        [Test]
        public void AimLead_PrefersIntent_ThenVelocity_ThenZero()
        {
            Assert.AreEqual(Vector2.right, AimLead.Direction(new Vector2(0.5f, 0f), Vector2.up * 5f));
            Assert.AreEqual(Vector2.up, AimLead.Direction(Vector2.zero, Vector2.up * 5f));
            Assert.AreEqual(Vector2.zero, AimLead.Direction(Vector2.zero, Vector2.up * 0.1f));
        }

        [Test]
        public void CueCooldown_BlocksWithinWindow()
        {
            var c = new CueCooldown();
            var key = new object();
            Assert.IsTrue(c.TryConsume(key, 0f, 0.1f));
            Assert.IsFalse(c.TryConsume(key, 0.05f, 0.1f));
            Assert.IsTrue(c.TryConsume(key, 0.2f, 0.1f));
        }
    }
}
