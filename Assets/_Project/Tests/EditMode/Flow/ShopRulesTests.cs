using System.Collections.Generic;
using System.Linq;
using LastDescent.Core;
using LastDescent.Flow;
using LastDescent.Player;
using LastDescent.Traps;
using NUnit.Framework;
using UnityEngine;

namespace LastDescent.Tests.Flow
{
    public class ShopRulesTests
    {
        [Test]
        public void Discounted_IsThirtyPercentOffRoundedHalfUp()
        {
            Assert.AreEqual(18, ShopRules.Discounted(25, 0.7f)); // 17.5 -> 18
            Assert.AreEqual(21, ShopRules.Discounted(30, 0.7f));
            Assert.AreEqual(63, ShopRules.Discounted(90, 0.7f));
            Assert.AreEqual(11, ShopRules.Discounted(15, 0.7f)); // 10.5 -> 11
            Assert.AreEqual(25, ShopRules.Discounted(25, 1f));
        }

        [Test]
        public void Discounted_FreeStaysFree_PaidNeverFree()
        {
            Assert.AreEqual(0, ShopRules.Discounted(0, 0.7f));
            Assert.AreEqual(0, ShopRules.Discounted(-5, 0.7f));
            Assert.AreEqual(1, ShopRules.Discounted(1, 0.1f));
        }

        [Test]
        public void CanBuy_AttackAndPotionForBothRoles_SupportDefenderOnly()
        {
            foreach (var role in new[] { PlayerRole.Attacker, PlayerRole.Defender })
            {
                Assert.IsTrue(ShopRules.CanBuy(ShopCategory.Attack, role), role.ToString());
                Assert.IsTrue(ShopRules.CanBuy(ShopCategory.Potion, role), role.ToString());
            }
            Assert.IsTrue(ShopRules.CanBuy(ShopCategory.Support, PlayerRole.Defender));
            Assert.IsFalse(ShopRules.CanBuy(ShopCategory.Support, PlayerRole.Attacker));
        }

        [Test]
        public void CategoryOf_SortsItemTypes()
        {
            var created = new List<Object>();
            try
            {
                Assert.AreEqual(ShopCategory.Attack, ShopRules.CategoryOf(Make<GrenadeDefinition>("bomb", created)));
                Assert.AreEqual(ShopCategory.Potion, ShopRules.CategoryOf(Make<PotionDefinition>("potion", created)));
                Assert.AreEqual(ShopCategory.Support, ShopRules.CategoryOf(Make<TrapDefinition>("trap", created)));
            }
            finally { foreach (var o in created) Object.DestroyImmediate(o); }
        }

        [Test]
        public void Roll_GuaranteesPotionAttackAndSupport()
        {
            var created = new List<Object>();
            try
            {
                var entries = new List<ShopEntry> { new() { Item = Make<PotionDefinition>("potion", created), Restocks = true } };
                for (int i = 0; i < 3; i++) entries.Add(new ShopEntry { Item = Make<GrenadeDefinition>($"bomb{i}", created) });
                for (int i = 0; i < 6; i++) entries.Add(new ShopEntry { Item = Make<TrapDefinition>($"trap{i}", created) });
                var pool = ScriptableObject.CreateInstance<ShopPool>();
                created.Add(pool);
                pool.EditorSet(entries);

                for (int seed = 0; seed < 50; seed++)
                {
                    var stock = pool.Roll(4, seed);
                    Assert.AreEqual(4, stock.Count, $"seed {seed}");
                    Assert.AreEqual(4, stock.Distinct().Count(), $"seed {seed}");
                    Assert.IsTrue(stock[0].Restocks, $"seed {seed}");
                    Assert.GreaterOrEqual(stock.Count(e => e.Category == ShopCategory.Attack), 2, $"seed {seed}");
                    Assert.GreaterOrEqual(stock.Count(e => e.Category == ShopCategory.Support), 1, $"seed {seed}");
                }
            }
            finally { foreach (var o in created) Object.DestroyImmediate(o); }
        }

        [Test]
        public void PriceOf_AppliesPoolMultiplier()
        {
            var pool = ScriptableObject.CreateInstance<ShopPool>();
            try
            {
                Assert.AreEqual(ShopRules.DefaultPriceMultiplier, pool.PriceMultiplier, 1e-6f);
                Assert.AreEqual(35, pool.PriceOf(new ShopEntry { PriceOverride = 50 }));
                Assert.AreEqual(0, pool.PriceOf(null));
            }
            finally { Object.DestroyImmediate(pool); }
        }

        private static T Make<T>(string name, List<Object> created) where T : ScriptableObject
        {
            var item = ScriptableObject.CreateInstance<T>();
            item.name = name;
            created.Add(item);
            return item;
        }
    }
}
