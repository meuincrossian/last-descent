using System;
using System.Collections;
using System.Linq;
using LastDescent.Boss;
using LastDescent.Core;
using LastDescent.DebugTools;
using LastDescent.Net;
using LastDescent.Player;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LastDescent.Tests.PlayMode
{
    /// <summary>
    /// The Defender's boss-room job: a pylon must break under a player's real weapon (auto-aim + attack held),
    /// with no cheats doing the damage. Catches pylons that auto-aim ignores or that hits never reach.
    /// </summary>
    public class BossPylonTests
    {
        private static readonly Vector2 BossRoom = new(186.5f, 33.5f);

        /// <summary>Holds attack and points at a fixed spot; everything else idle.</summary>
        private sealed class HoldAttackIntent : IPlayerIntent
        {
            public Vector2 Target;
            public bool Fire = true;
            public Vector2 Move => Vector2.zero;
            public Vector2 PointerWorld => Target;
            public bool FireHeld => Fire;
#pragma warning disable CS0067
            public event Action DodgePressed, GrenadePressed, SwapWeaponPressed, InteractPressed, UsePotionPressed,
                GiftGoldPressed, SendSupplyPressed, PrimaryPressed, SecondaryPressed;
            public event Action<int> SlotSelected, SlotCycled, PingPressed;
#pragma warning restore CS0067
        }

        [SetUp]
        public void SetUp() => DebugBoot.SuppressAutoStart = true;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            DebugBoot.SuppressAutoStart = false;
            DebugCheats.SetGodMode(false);
            if (NetworkManager.Singleton) NetworkManager.Singleton.Shutdown();
            yield return null;
            if (NetworkManager.Singleton) UnityEngine.Object.Destroy(NetworkManager.Singleton.gameObject);
            yield return null;
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator PlayerAttack_BreaksActivePylon()
        {
            // Arrange: solo run, both players in the boss room, fight started.
            SceneManager.LoadScene("Assets/_Project/Scenes/Game.unity");
            yield return Until(() => SessionService.Instance != null, 10f, "SessionService never appeared");
            Assert.IsTrue(SessionService.Instance.StartSoloWithBot());
            yield return Until(() => PlayerRegistry.All.Count == 2, 10f, "Players missing");
            DebugCheats.SetGodMode(true);
            var human = (PlayerAvatar)PlayerRegistry.All.First(p => !p.IsBot);
            foreach (var p in PlayerRegistry.All) p.ServerTeleport(BossRoom + UnityEngine.Random.insideUnitCircle);
            yield return new WaitForSeconds(1f);
            BossEncounter.Request();
            ArmorPylon pylon = null;
            yield return Until(() => (pylon = UnityEngine.Object.FindObjectsByType<ArmorPylon>(FindObjectsSortMode.None)
                .FirstOrDefault(x => x.IsActive)) != null, 20f, "No pylon became active after the fight started");

            // Act: stand just outside the pylon (away from the boss) and keep attacking.
            var intent = new HoldAttackIntent { Target = pylon.transform.position };
            human.SetIntent(intent);
            Vector2 outward = ((Vector2)pylon.transform.position - BossRoom).normalized;
            Vector2 spot = (Vector2)pylon.transform.position + outward * 1.2f;
            float end = Time.realtimeSinceStartup + 90f;
            while (pylon.State != ArmorPylon.PylonState.Destroyed && Time.realtimeSinceStartup < end)
            {
                human.ServerTeleport(spot); // knockback from the boss must not carry the player away
                yield return new WaitForSeconds(0.5f);
            }

            // Assert
            Assert.AreEqual(ArmorPylon.PylonState.Destroyed, pylon.State,
                $"Pylon survived 90 s of attacks (health {pylon.Health.Current}/{pylon.Health.Max}).");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator PlayerAttack_ReducesBossHealth()
        {
            // Arrange: solo run, both players in the boss room, fight started, every pylon still standing.
            SceneManager.LoadScene("Assets/_Project/Scenes/Game.unity");
            yield return Until(() => SessionService.Instance != null, 10f, "SessionService never appeared");
            Assert.IsTrue(SessionService.Instance.StartSoloWithBot());
            yield return Until(() => PlayerRegistry.All.Count == 2, 10f, "Players missing");
            DebugCheats.SetGodMode(true);
            var human = (PlayerAvatar)PlayerRegistry.All.First(p => !p.IsBot);
            foreach (var p in PlayerRegistry.All) p.ServerTeleport(BossRoom + UnityEngine.Random.insideUnitCircle);
            yield return new WaitForSeconds(1f);
            BossEncounter.Request();
            Guardian boss = null;
            yield return Until(() => (boss = UnityEngine.Object.FindFirstObjectByType<Guardian>()) != null
                && BossEncounter.IsActive, 20f, "The boss fight never started");

            // Act: stay next to the boss and keep attacking it for 45 s (the player's normal weapon, no cheats).
            var intent = new HoldAttackIntent();
            human.SetIntent(intent);
            float end = Time.realtimeSinceStartup + 45f;
            while (Time.realtimeSinceStartup < end && boss.Health.IsAlive)
            {
                Vector2 b = boss.transform.position;
                intent.Target = b;
                human.ServerTeleport(b + Vector2.left * 1.2f);
                yield return new WaitForSeconds(0.25f);
            }
            Debug.Log($"[LD] Boss after 45 s: HP {boss.Health.Current}/{boss.Health.Max}, armor {boss.ArmorFraction:P0}");

            // Assert: steady hits must get through the pylon armor and take HP, even with all four pylons up.
            Assert.Less(boss.Health.Current, boss.Health.Max,
                $"45 s of attacks did not take any boss HP (armor {boss.ArmorFraction:P0}).");
        }

#if UNITY_EDITOR
        [UnityTest, Timeout(180000)]
        public IEnumerator GunAttacker_OutOfEnergyWithMinionsAround_StillBreaksPylon()
        {
            // Arrange: the playtest report — an Attacker with a gun, energy spent, minions spawning around the pylons.
            yield return StartBossFight();
            var human = (PlayerAvatar)PlayerRegistry.All.First(p => !p.IsBot);
            var holder = human.GetComponent<WeaponHolder>();
            var pistol = UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponDefinition>(
                "Assets/_Project/Data/Player/Weapons/Gun_Pistol.asset");
            holder.ServerSetLoadout(pistol);
            holder.ServerAddEnergy(-10000);
            ArmorPylon pylon = UnityEngine.Object.FindObjectsByType<ArmorPylon>(FindObjectsSortMode.None).First(x => x.IsActive);
            yield return new WaitForSeconds(11f); // past the 10 s mark: minions are out

            // Act: stand 4 m from the pylon with attack held; aim is left to auto-aim (no pointer target).
            var intent = new HoldAttackIntent { Target = (Vector2)pylon.transform.position + Vector2.left * 30f };
            human.SetIntent(intent);
            Vector2 outward = ((Vector2)pylon.transform.position - BossRoom).normalized;
            Vector2 spot = (Vector2)pylon.transform.position + outward * 4f;
            float end = Time.realtimeSinceStartup + 60f;
            while (pylon.State != ArmorPylon.PylonState.Destroyed && Time.realtimeSinceStartup < end)
            {
                human.ServerTeleport(spot);
                yield return new WaitForSeconds(0.5f);
            }

            // Assert
            Assert.AreEqual(ArmorPylon.PylonState.Destroyed, pylon.State,
                $"Pylon survived 60 s (health {pylon.Health.Current}/{pylon.Health.Max}, energy {holder.Energy}).");
        }
#endif

        [UnityTest, Timeout(180000)]
        public IEnumerator Bot_AloneInBossFight_DamagesBoss()
        {
            // Arrange: the human stands still out of the way; only the bot fights.
            yield return StartBossFight();
            var human = (PlayerAvatar)PlayerRegistry.All.First(p => !p.IsBot);
            human.SetIntent(new HoldAttackIntent { Target = BossRoom, Fire = false });
            human.ServerTeleport(BossRoom + new Vector2(0f, -7f));
            var boss = UnityEngine.Object.FindFirstObjectByType<Guardian>();
            var pylons = UnityEngine.Object.FindObjectsByType<ArmorPylon>(FindObjectsSortMode.None);
            float pylonHp() => pylons.Sum(x => x.Health.Current);
            float startPylons = pylonHp();

            // Act: 60 s with only the bot attacking.
            float end = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < end && boss.Health.IsAlive)
            {
                human.ServerTeleport(BossRoom + new Vector2(0f, -7f));
                yield return new WaitForSeconds(0.5f);
            }
            Debug.Log($"[LD] Bot alone 60 s: boss HP {boss.Health.Current}/{boss.Health.Max}, armor {boss.ArmorFraction:P0}, pylon HP {startPylons} -> {pylonHp()}");

            // Assert: in a minute the bot must break at least one pylon or take boss HP (chipping is not enough).
            Assert.IsTrue(boss.Health.Current < boss.Health.Max || pylons.Any(x => x.State == ArmorPylon.PylonState.Destroyed),
                "The bot neither broke a pylon nor took boss HP in 60 s.");
        }

        private IEnumerator StartBossFight()
        {
            SceneManager.LoadScene("Assets/_Project/Scenes/Game.unity");
            yield return Until(() => SessionService.Instance != null, 10f, "SessionService never appeared");
            Assert.IsTrue(SessionService.Instance.StartSoloWithBot());
            yield return Until(() => PlayerRegistry.All.Count == 2, 10f, "Players missing");
            DebugCheats.SetGodMode(true);
            foreach (var p in PlayerRegistry.All) p.ServerTeleport(BossRoom + UnityEngine.Random.insideUnitCircle);
            yield return new WaitForSeconds(1f);
            BossEncounter.Request();
            yield return Until(() => BossEncounter.IsActive
                && UnityEngine.Object.FindObjectsByType<ArmorPylon>(FindObjectsSortMode.None).Any(x => x.IsActive),
                20f, "The boss fight never started");
        }

        private static IEnumerator Until(Func<bool> condition, float seconds, string failure)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail(failure);
                yield return null;
            }
        }
    }
}
