using System.Collections.Generic;
using LastDescent.Enemies;
using NUnit.Framework;
using UnityEngine;

namespace LastDescent.Tests.Enemies
{
    public class LootTableTests
    {
        private GameObject _orb, _potion;

        [SetUp]
        public void SetUp()
        {
            _orb = new GameObject("orb");
            _potion = new GameObject("potion");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_orb);
            Object.DestroyImmediate(_potion);
        }

        [Test]
        public void Roll_SameSeed_SameDrops()
        {
            var table = new List<LootEntry>
            {
                new() { PickupPrefab = _orb, Chance = 0.5f, MinCount = 1, MaxCount = 3 },
                new() { PickupPrefab = _potion, Chance = 0.2f, MinCount = 1, MaxCount = 1 },
            };
            for (int seed = 0; seed < 50; seed++)
            {
                var a = LootTable.Roll(table, new System.Random(seed));
                var b = LootTable.Roll(table, new System.Random(seed));
                Assert.AreEqual(a.Count, b.Count);
                for (int i = 0; i < a.Count; i++)
                {
                    Assert.AreSame(a[i].Prefab, b[i].Prefab);
                    Assert.AreEqual(a[i].Count, b[i].Count);
                }
            }
        }

        [Test]
        public void Roll_ChanceOneAndZero_AreRespected_CountsInRange()
        {
            var table = new List<LootEntry>
            {
                new() { PickupPrefab = _orb, Chance = 1f, MinCount = 2, MaxCount = 4 },
                new() { PickupPrefab = _potion, Chance = 0f, MinCount = 1, MaxCount = 1 },
            };
            var rng = new System.Random(99);
            for (int i = 0; i < 200; i++)
            {
                var drops = LootTable.Roll(table, rng);
                Assert.AreEqual(1, drops.Count);
                Assert.AreSame(_orb, drops[0].Prefab);
                Assert.That(drops[0].Count, Is.InRange(2, 4));
            }
        }

        [Test]
        public void Roll_ChanceHalf_DropsRoughlyHalfTheTime()
        {
            var table = new List<LootEntry> { new() { PickupPrefab = _orb, Chance = 0.5f } };
            var rng = new System.Random(12345);
            int hits = 0;
            for (int i = 0; i < 2000; i++) hits += LootTable.Roll(table, rng).Count;
            Assert.That(hits, Is.InRange(900, 1100));
        }

        [Test]
        public void Roll_UnwiredPrefab_IsSkipped()
        {
            var table = new List<LootEntry> { new() { Label = "Energy orb", PickupPrefab = null, Chance = 1f } };
            Assert.IsEmpty(LootTable.Roll(table, new System.Random(1)));
        }
    }
}
