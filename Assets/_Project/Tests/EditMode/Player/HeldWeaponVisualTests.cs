using LastDescent.Player;
using NUnit.Framework;
using UnityEngine;

namespace LastDescent.Tests.Player
{
    public class HeldWeaponVisualTests
    {
        private const float Eps = 1e-3f;

        // The icon's own pointing direction after the hand rotation (and optional vertical flip).
        private static float PointingAfter(float rotation, float iconDegrees, bool mirrored)
        {
            float a = iconDegrees * Mathf.Deg2Rad;
            var dir = new Vector2(Mathf.Cos(a), mirrored ? -Mathf.Sin(a) : Mathf.Sin(a));
            dir = Quaternion.Euler(0f, 0f, rotation) * dir;
            return Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        }

        [TestCase(0f, 225f, false)]
        [TestCase(180f, 225f, true)]
        [TestCase(-90f, 0f, false)]
        [TestCase(135f, 0f, true)]
        public void PivotRotation_IconPointsAtAim(float aim, float icon, bool mirrored)
        {
            float rot = HeldWeaponVisual.PivotRotation(aim, icon, mirrored);
            Assert.AreEqual(0f, Mathf.DeltaAngle(aim, PointingAfter(rot, icon, mirrored)), Eps);
        }

        [Test]
        public void SwingOffset_GoesFromHalfArcToMinusHalfArc()
        {
            Assert.AreEqual(75f, HeldWeaponVisual.SwingOffset(0f, 150f), Eps);
            Assert.AreEqual(-75f, HeldWeaponVisual.SwingOffset(1f, 150f), Eps);
            Assert.Less(HeldWeaponVisual.SwingOffset(0.5f, 150f), 0f, "ease-out: past the aim line by half time");
        }

        [Test]
        public void Kick_DecaysQuadraticallyToZero()
        {
            Assert.AreEqual(1f, HeldWeaponVisual.Kick(1f), Eps);
            Assert.AreEqual(0f, HeldWeaponVisual.Kick(0f), Eps);
            Assert.AreEqual(0.25f, HeldWeaponVisual.Kick(0.5f), Eps);
        }
    }
}
