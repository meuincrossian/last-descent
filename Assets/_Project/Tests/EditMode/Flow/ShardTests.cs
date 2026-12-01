using System.Collections.Generic;
using LastDescent.Core;
using LastDescent.Flow;
using NUnit.Framework;

namespace LastDescent.Tests.Flow
{
    public class ShardTests
    {
        [Test]
        public void Inventory_AddsBitsAndCounts()
        {
            var inv = new ShardInventory(0);
            Assert.AreEqual(0, inv.Count);
            inv = inv.With(ShardRules.Ember).With(ShardRules.Crimson);
            Assert.AreEqual(0b0101, inv.Mask);
            Assert.AreEqual(2, inv.Count);
            Assert.IsTrue(inv.Has(2));
            Assert.IsFalse(inv.Has(1));
            Assert.AreEqual(inv.Mask, inv.With(ShardRules.Ember).Mask, "adding twice is a no-op");
            Assert.AreEqual(inv.Mask, inv.With(7).Mask, "out of range ignored");
        }

        [Test]
        public void Resonance_NeedsShardsOneToThree()
        {
            Assert.IsFalse(new ShardInventory(0b0011).HasResonance);
            Assert.IsFalse(new ShardInventory(0b1011).HasResonance, "Abyss does not replace Crimson");
            Assert.IsTrue(new ShardInventory(0b0111).HasResonance);
            Assert.IsFalse(new ShardInventory(0b0111).IsComplete);
            Assert.IsTrue(new ShardInventory(0b1111).IsComplete);
        }

        [Test]
        public void Added_ListsNewShards()
        {
            CollectionAssert.AreEqual(new[] { 1, 3 }, ShardInventory.Added(new ShardInventory(0b0101), new ShardInventory(0b1111)));
        }

        [Test]
        public void Rules_MatchTheGdd()
        {
            Assert.IsTrue(ShardRules.CanCollect(ShardRules.Ember, PlayerRole.None));
            Assert.IsTrue(ShardRules.CanCollect(ShardRules.Arcane, PlayerRole.Defender));
            Assert.IsFalse(ShardRules.CanCollect(ShardRules.Arcane, PlayerRole.Attacker));
            Assert.IsTrue(ShardRules.CanCollect(ShardRules.Crimson, PlayerRole.Attacker));
            Assert.IsFalse(ShardRules.CanCollect(ShardRules.Crimson, PlayerRole.Defender));
            Assert.IsTrue(ShardRules.CanCollect(ShardRules.Abyss, PlayerRole.Attacker));
        }

        [Test]
        public void ChooseCollector_PrefersRequiredRoleEvenIfFarther()
        {
            var roles = new List<PlayerRole> { PlayerRole.Attacker, PlayerRole.Defender };
            var alive = new List<bool> { true, true };
            var dist = new List<float> { 1f, 30f };
            Assert.AreEqual(1, ShardRules.ChooseCollector(ShardRules.Arcane, roles, alive, dist));
            Assert.AreEqual(0, ShardRules.ChooseCollector(ShardRules.Crimson, roles, alive, dist));
            Assert.AreEqual(0, ShardRules.ChooseCollector(ShardRules.Abyss, roles, alive, dist), "anyone: the nearest");
        }

        [Test]
        public void ChooseCollector_FallsBackSoNoShardIsLost()
        {
            var roles = new List<PlayerRole> { PlayerRole.Attacker, PlayerRole.Defender };
            Assert.AreEqual(0, ShardRules.ChooseCollector(ShardRules.Arcane, roles, new List<bool> { true, false }, new List<float> { 5f, 1f }));
            Assert.AreEqual(-1, ShardRules.ChooseCollector(ShardRules.Arcane, roles, new List<bool> { false, false }, new List<float> { 5f, 1f }));
        }
    }
}
