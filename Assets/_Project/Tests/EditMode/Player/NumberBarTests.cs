using LastDescent.Core;
using LastDescent.Player;
using NUnit.Framework;

namespace LastDescent.Tests.Player
{
    /// <summary>Simple controls: number keys pick the throwable, Space uses it.</summary>
    public class NumberBarTests
    {
        [Test]
        public void AttackerKey3_IsBomb()
        {
            Assert.AreEqual(GrenadeThrower.Throwable.Bomb, GrenadeThrower.ForKey(PlayerRole.Attacker, 3));
        }

        [Test]
        public void AttackerKeys1And2_AreWeapons()
        {
            Assert.AreEqual(GrenadeThrower.Throwable.None, GrenadeThrower.ForKey(PlayerRole.Attacker, 1));
            Assert.AreEqual(GrenadeThrower.Throwable.None, GrenadeThrower.ForKey(PlayerRole.Attacker, 2));
        }

        [Test]
        public void DefenderKeys3And4_AreStickyBombAndNet()
        {
            Assert.AreEqual(GrenadeThrower.Throwable.StickyBomb, GrenadeThrower.ForKey(PlayerRole.Defender, 3));
            Assert.AreEqual(GrenadeThrower.Throwable.SlowNet, GrenadeThrower.ForKey(PlayerRole.Defender, 4));
            Assert.AreEqual(GrenadeThrower.Throwable.None, GrenadeThrower.ForKey(PlayerRole.Defender, 2));
        }

        [Test]
        public void BeforeRoleSplit_NoThrowables()
        {
            Assert.AreEqual(GrenadeThrower.Throwable.None, GrenadeThrower.ForKey(PlayerRole.None, 3));
        }
    }
}
