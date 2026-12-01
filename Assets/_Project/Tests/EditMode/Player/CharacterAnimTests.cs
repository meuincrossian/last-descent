using System.Collections.Generic;
using LastDescent.Player;
using NUnit.Framework;
using UnityEngine;

namespace LastDescent.Tests.Player
{
    public class CharacterAnimTests
    {
        [Test]
        public void FacingFromDirection()
        {
            Assert.AreEqual(Facing.Left, CharacterAnim.FromDirection(new Vector2(-1f, 0.5f), Facing.Front));
            Assert.AreEqual(Facing.Back, CharacterAnim.FromDirection(new Vector2(0.2f, 1f), Facing.Front));
            Assert.AreEqual(Facing.Front, CharacterAnim.FromDirection(new Vector2(0f, -1f), Facing.Back));
            Assert.AreEqual(Facing.Right, CharacterAnim.FromDirection(Vector2.zero, Facing.Right));
        }

        [Test]
        public void StateNamesMatchPackControllers()
        {
            Assert.AreEqual("Move_Left", CharacterAnim.StateName(CharacterAction.Move, Facing.Left));
            Assert.AreEqual("Death_Back", CharacterAnim.StateName(CharacterAction.Death, Facing.Back));
        }

        [Test]
        public void ChoosePriority()
        {
            Assert.AreEqual(CharacterAction.Death, CharacterAnim.Choose(true, true, true, true));
            Assert.AreEqual(CharacterAction.Hit, CharacterAnim.Choose(false, true, true, true));
            Assert.AreEqual(CharacterAction.Attack, CharacterAnim.Choose(false, false, true, true));
            Assert.AreEqual(CharacterAction.Idle, CharacterAnim.Choose(false, false, false, false));
        }
    }
}
