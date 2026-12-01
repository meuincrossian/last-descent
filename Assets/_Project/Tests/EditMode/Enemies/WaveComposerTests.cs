using System.Collections.Generic;
using LastDescent.Enemies;
using NUnit.Framework;
using UnityEngine;

namespace LastDescent.Tests.Enemies
{
    public class WaveComposerTests
    {
        private EnemyDefinition _cheap, _mid, _heavy;
        private List<WaveEntry> _pool;

        [SetUp]
        public void SetUp()
        {
            _cheap = ScriptableObject.CreateInstance<EnemyDefinition>();
            _mid = ScriptableObject.CreateInstance<EnemyDefinition>();
            _heavy = ScriptableObject.CreateInstance<EnemyDefinition>();
            _pool = new List<WaveEntry>
            {
                new() { Enemy = _cheap, Weight = 3, Cost = 1 },
                new() { Enemy = _mid, Weight = 2, Cost = 2 },
                new() { Enemy = _heavy, Weight = 1, Cost = 3, MaxPerWave = 1 },
            };
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_cheap);
            Object.DestroyImmediate(_mid);
            Object.DestroyImmediate(_heavy);
        }

        [Test]
        public void Compose_ManySeeds_StaysWithinBudgetAndCount()
        {
            for (int seed = 1; seed <= 300; seed++)
            {
                var wave = WaveComposer.Compose(_pool, 7, 4, new System.Random(seed));
                Assert.LessOrEqual(WaveComposer.CostOf(wave, _pool), 7, $"seed {seed}");
                Assert.LessOrEqual(wave.Count, 4, $"seed {seed}");
                Assert.Greater(wave.Count, 0, $"seed {seed}");
            }
        }

        [Test]
        public void Compose_RespectsMaxPerWave()
        {
            for (int seed = 1; seed <= 200; seed++)
            {
                var wave = WaveComposer.Compose(_pool, 20, 0, new System.Random(seed));
                Assert.LessOrEqual(wave.FindAll(e => e == _heavy).Count, 1);
            }
        }

        [Test]
        public void Compose_FillsUntilNothingAffordable()
        {
            var wave = WaveComposer.Compose(_pool, 5, 0, new System.Random(42));
            Assert.AreEqual(5, WaveComposer.CostOf(wave, _pool), "cheapest costs 1, so the budget is always spent exactly");
        }

        [Test]
        public void Compose_SameSeed_SameWave()
        {
            var a = WaveComposer.Compose(_pool, 9, 5, new System.Random(7));
            var b = WaveComposer.Compose(_pool, 9, 5, new System.Random(7));
            CollectionAssert.AreEqual(a, b);
        }

        [Test]
        public void Compose_BudgetBelowCheapest_IsEmpty()
        {
            var pool = new List<WaveEntry> { new() { Enemy = _mid, Weight = 1, Cost = 2 } };
            Assert.IsEmpty(WaveComposer.Compose(pool, 1, 3, new System.Random(1)));
        }

        [Test]
        public void RoomEncounter_SpawnsNextWaveOnlyAfterClearAndDelay()
        {
            var waves = new List<List<EnemyDefinition>> { new() { _cheap, _cheap }, new() { _mid } };
            var program = new RoomEncounterProgram(waves, firstWaveDelay: 1f, delayBetweenWaves: 2f, nextWaveAtAlive: 0);
            var spawns = new List<EnemyDefinition>();

            program.Tick(0.5f, 0, spawns);
            Assert.IsEmpty(spawns);
            program.Tick(0.6f, 0, spawns);
            Assert.AreEqual(2, spawns.Count);
            spawns.Clear();

            program.Tick(5f, 2, spawns); // wave 1 still alive
            Assert.IsEmpty(spawns);
            program.Tick(1f, 0, spawns); // cleared, delay running
            Assert.IsEmpty(spawns);
            program.Tick(1.1f, 0, spawns);
            Assert.AreEqual(1, spawns.Count);
            Assert.IsTrue(program.IsComplete);
        }

        [Test]
        public void Trickle_RespectsTotalAndAliveCap()
        {
            var settings = new TrickleSettings { TotalCount = 5, StartDelay = 0f, StartInterval = 1f, EndInterval = 1f, MinBurst = 3, MaxBurst = 3, MaxAlive = 2 };
            var program = new TrickleProgram(_pool, settings, new System.Random(3));
            var spawns = new List<EnemyDefinition>();

            program.Tick(0.1f, 0, spawns);
            Assert.AreEqual(2, spawns.Count, "burst clipped by alive cap");
            program.Tick(1.1f, 2, spawns);
            Assert.AreEqual(2, spawns.Count, "cap reached: wait");
            program.Tick(0.1f, 0, spawns);
            Assert.AreEqual(4, spawns.Count);
            program.Tick(1.1f, 0, spawns);
            Assert.AreEqual(5, spawns.Count, "total reached");
            Assert.IsTrue(program.IsComplete);
        }

        [Test]
        public void BossPylon_HigherLevel_FasterAndBigger()
        {
            var settings = new TrickleSettings { TotalCount = -1, StartDelay = 0f, StartInterval = 10f, MinBurst = 1, MaxBurst = 1, MaxAlive = 3 };
            var program = new BossPylonProgram(_pool, settings, 0.5f, 1, 2, new System.Random(1));
            Assert.AreEqual(10f, program.CurrentInterval(), 1e-4f);
            program.SetLevel(2);
            Assert.AreEqual(2.5f, program.CurrentInterval(), 1e-4f);
            Assert.AreEqual(7, program.MaxAlive);
            var spawns = new List<EnemyDefinition>();
            program.Tick(0.1f, 0, spawns);
            Assert.AreEqual(3, spawns.Count);
            Assert.IsFalse(program.IsComplete);
        }
    }
}
