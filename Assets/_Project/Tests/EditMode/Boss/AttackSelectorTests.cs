using System.Collections.Generic;
using LastDescent.Boss;
using NUnit.Framework;

namespace LastDescent.Tests.Boss
{
    public class AttackSelectorTests
    {
        private sealed class FakeAttack : IAttackOption
        {
            public float Weight { get; set; } = 1f;
            public float Cooldown { get; set; }
            public int MinPhase { get; set; } = 1;
            public float MinRange { get; set; }
            public float MaxRange { get; set; } = 100f;
        }

        private static System.Random Rng() => new(42);

        [Test]
        public void Pick_RespectsCooldown()
        {
            var a = new FakeAttack { Cooldown = 5f };
            var sel = new AttackSelector(new List<IAttackOption> { a });
            Assert.AreEqual(0, sel.Pick(0f, 1, 1f, Rng()));
            sel.MarkUsed(0, 0f);
            Assert.AreEqual(-1, sel.Pick(4.9f, 1, 1f, Rng()));
            Assert.AreEqual(0, sel.Pick(5f, 1, 1f, Rng()));
        }

        [Test]
        public void MarkUsed_CooldownScaleShortensCooldown()
        {
            var sel = new AttackSelector(new List<IAttackOption> { new FakeAttack { Cooldown = 10f } });
            sel.MarkUsed(0, 0f, 0.5f);
            Assert.AreEqual(5f, sel.ReadyAt(0), 0.001f);
        }

        [Test]
        public void Pick_OnCooldown_FallsBackToOther()
        {
            var sel = new AttackSelector(new List<IAttackOption> { new FakeAttack { Weight = 100f, Cooldown = 10f }, new FakeAttack() });
            sel.MarkUsed(0, 0f);
            for (int i = 0; i < 50; i++) Assert.AreEqual(1, sel.Pick(1f, 1, 1f, Rng()));
        }

        [Test]
        public void Pick_WeightsBiasTheChoice()
        {
            var sel = new AttackSelector(new List<IAttackOption> { new FakeAttack { Weight = 3f }, new FakeAttack { Weight = 1f } });
            var rng = Rng();
            int heavy = 0;
            const int n = 4000;
            for (int i = 0; i < n; i++) if (sel.Pick(0f, 1, 1f, rng) == 0) heavy++;
            Assert.That(heavy / (float)n, Is.EqualTo(0.75f).Within(0.04f));
        }

        [Test]
        public void Pick_ZeroWeightNeverChosen()
        {
            var sel = new AttackSelector(new List<IAttackOption> { new FakeAttack { Weight = 0f }, new FakeAttack() });
            var rng = Rng();
            for (int i = 0; i < 100; i++) Assert.AreEqual(1, sel.Pick(0f, 1, 1f, rng));
        }

        [Test]
        public void Pick_PhaseGate()
        {
            var sel = new AttackSelector(new List<IAttackOption> { new FakeAttack { MinPhase = 2 } });
            Assert.AreEqual(-1, sel.Pick(0f, 1, 1f, Rng()));
            Assert.AreEqual(0, sel.Pick(0f, 2, 1f, Rng()));
        }

        [Test]
        public void Pick_RangeGate()
        {
            var sel = new AttackSelector(new List<IAttackOption> { new FakeAttack { MinRange = 4f, MaxRange = 12f } });
            Assert.AreEqual(-1, sel.Pick(0f, 1, 2f, Rng()));
            Assert.AreEqual(0, sel.Pick(0f, 1, 8f, Rng()));
            Assert.AreEqual(-1, sel.Pick(0f, 1, 13f, Rng()));
        }

        [Test]
        public void Pick_ExtraFilterVetoes()
        {
            var sel = new AttackSelector(new List<IAttackOption> { new FakeAttack(), new FakeAttack() });
            var rng = Rng();
            for (int i = 0; i < 50; i++) Assert.AreEqual(1, sel.Pick(0f, 1, 1f, rng, idx => idx != 0));
        }
    }
}
