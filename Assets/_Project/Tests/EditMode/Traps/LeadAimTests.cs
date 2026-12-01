using System.Collections.Generic;
using LastDescent.Core;
using LastDescent.Traps;
using NUnit.Framework;
using UnityEngine;

namespace LastDescent.Tests.Traps
{
    public class LeadAimTests
    {
        private const float Tolerance = 1e-3f;

        [Test]
        public void StationaryTarget_AimsAtTarget()
        {
            var p = LeadAim.InterceptPoint(Vector2.zero, new Vector2(5f, 0f), Vector2.zero, 10f);
            Assert.AreEqual(5f, p.x, Tolerance);
            Assert.AreEqual(0f, p.y, Tolerance);
        }

        [Test]
        public void CrossingTarget_BoltAndTargetArriveTogether()
        {
            Vector2 shooter = Vector2.zero, target = new(6f, 0f), vel = new(0f, 3f);
            const float speed = 13f;
            Assert.IsTrue(LeadAim.TryInterceptTime(shooter, target, vel, speed, out float t));
            Vector2 meet = target + vel * t;
            Assert.AreEqual(speed * t, (meet - shooter).magnitude, Tolerance);
            Assert.Greater(meet.y, 0f, "aim leads in the direction of travel");
            Assert.AreEqual(meet, LeadAim.InterceptPoint(shooter, target, vel, speed));
        }

        [Test]
        public void TargetFasterThanBolt_RunningAway_FallsBackToTarget()
        {
            var target = new Vector2(5f, 0f);
            Assert.IsFalse(LeadAim.TryInterceptTime(Vector2.zero, target, new Vector2(20f, 0f), 10f, out _));
            Assert.AreEqual(target, LeadAim.InterceptPoint(Vector2.zero, target, new Vector2(20f, 0f), 10f));
        }

        [Test]
        public void TargetApproaching_InterceptsEarlier()
        {
            Assert.IsTrue(LeadAim.TryInterceptTime(Vector2.zero, new Vector2(10f, 0f), new Vector2(-5f, 0f), 5f, out float t));
            Assert.AreEqual(1f, t, Tolerance); // they meet at x = 5
        }

        [Test]
        public void ZeroSpeed_FallsBack()
        {
            Assert.IsFalse(LeadAim.TryInterceptTime(Vector2.zero, Vector2.one, Vector2.zero, 0f, out _));
        }
    }
}
