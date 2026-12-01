using System.Collections.Generic;
using LastDescent.Core;
using LastDescent.Flow;
using NUnit.Framework;

namespace LastDescent.Tests.Flow
{
    public class StockRollerTests
    {
        private static readonly List<string> Pool = new() { "sword", "pistol", "shotgun", "potion", "spikes", "armor", "bow" };

        [Test]
        public void SameSeed_SameStock()
        {
            CollectionAssert.AreEqual(StockRoller.Roll(Pool, _ => 1f, 4, 42), StockRoller.Roll(Pool, _ => 1f, 4, 42));
        }

        [Test]
        public void Roll_IsDistinctAndClamped()
        {
            var four = StockRoller.Roll(Pool, _ => 1f, 4, 7);
            Assert.AreEqual(4, four.Count);
            CollectionAssert.AllItemsAreUnique(four);
            Assert.AreEqual(Pool.Count, StockRoller.Roll(Pool, _ => 1f, 99, 7).Count);
            Assert.AreEqual(0, StockRoller.Roll(new List<string>(), _ => 1f, 4, 7).Count);
        }

        [Test]
        public void MustInclude_GuaranteesAPotion()
        {
            for (int seed = 0; seed < 50; seed++)
                Assert.AreEqual("potion", StockRoller.Roll(Pool, _ => 1f, 4, seed, s => s == "potion")[0], $"seed {seed}");
        }

        [Test]
        public void ZeroWeight_NeverRolled()
        {
            for (int seed = 0; seed < 50; seed++)
                CollectionAssert.DoesNotContain(StockRoller.Roll(Pool, s => s == "bow" ? 0f : 1f, 4, seed), "bow");
        }
    }
}
