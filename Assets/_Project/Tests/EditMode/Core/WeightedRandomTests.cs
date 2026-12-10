using System.Collections.Generic;
using LastDescent.Core;
using NUnit.Framework;

namespace LastDescent.Tests.Core
{
    public class WeightedRandomTests
    {
        [Test]
        public void Pick_ZeroWeightItem_IsNeverChosen()
        {
            var items = new List<string> { "never", "always" };
            var rng = new System.Random(1234);
            for (int i = 0; i < 200; i++)
                Assert.AreEqual("always", WeightedRandom.Pick(items, s => s == "never" ? 0f : 1f, rng));
        }

        [Test]
        public void Pick_EmptyList_ReturnsDefault()
        {
            Assert.IsNull(WeightedRandom.Pick(new List<string>(), _ => 1f, new System.Random(1)));
        }

        [Test]
        public void PickDistinct_ReturnsNoDuplicates()
        {
            var items = new List<int> { 1, 2, 3, 4, 5 };
            var picked = WeightedRandom.PickDistinct(items, _ => 1f, 3, new System.Random(7));
            Assert.AreEqual(3, picked.Count);
            CollectionAssert.AllItemsAreUnique(picked);
        }

        [Test]
        public void PickDistinct_CountLargerThanList_ReturnsWholeList()
        {
            var items = new List<int> { 1, 2 };
            Assert.AreEqual(2, WeightedRandom.PickDistinct(items, _ => 1f, 5, new System.Random(3)).Count);
        }
    }
}
