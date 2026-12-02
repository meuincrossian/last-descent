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
            public Vector2 Move => Vector2.zero;
            public Vector2 PointerWorld => Target;
            public bool FireHeld => true;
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
