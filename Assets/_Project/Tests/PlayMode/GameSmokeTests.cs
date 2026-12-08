using System.Collections;
using System.Linq;
using LastDescent.Core;
using LastDescent.DebugTools;
using LastDescent.Flow;
using LastDescent.Net;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LastDescent.Tests.PlayMode
{
    /// <summary>
    /// End-to-end smoke run of the real Game scene in solo-with-bot mode.
    /// Any Debug.LogError or exception during the run fails the test (Unity Test Framework default).
    /// </summary>
    public class GameSmokeTests
    {
        private static readonly Vector2 Room2Center = new(54.5f, 33.5f);

        [SetUp]
        public void SetUp() => DebugBoot.SuppressAutoStart = true;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            DebugBoot.SuppressAutoStart = false;
            if (NetworkManager.Singleton) NetworkManager.Singleton.Shutdown();
            yield return null;
            if (NetworkManager.Singleton) Object.Destroy(NetworkManager.Singleton.gameObject);
            yield return null;
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator SoloRun_StartsAtRound1_FirstThroughGateIsAttacker()
        {
            SceneManager.LoadScene("Assets/_Project/Scenes/Game.unity");
            yield return WaitUntil(() => SessionService.Instance != null, 10f, "SessionService never appeared");

            Assert.IsTrue(SessionService.Instance.StartSoloWithBot(), "StartSoloWithBot returned false");
            yield return WaitUntil(() => PlayerRegistry.All.Count == 2, 10f, "Expected human + bot players");
            Assert.AreEqual(1, PlayerRegistry.All.Count(p => p.IsBot), "Exactly one bot expected");

            // Design-doc start: the lobby, then round 1 in the easy room together; shard I when it is cleared.
            yield return WaitUntil(() => RunDirector.Instance && RunDirector.Instance.IsSpawned, 10f, "RunDirector missing");
            Assert.AreEqual(RoundPhase.Lobby, RunDirector.Instance.Phase, "The run should start in the lobby");
            Assert.AreEqual(0, RunDirector.Instance.RoundsCleared, "Nothing is cleared on spawn");
            var human = PlayerRegistry.All.First(p => !p.IsBot);
            TeleportAll(Room2Center);
            yield return WaitUntil(() => RunDirector.Instance.Phase == RoundPhase.Round1Easy, 10f, "Round 1 did not start in the easy room");
            yield return ClearUntil(() => RunDirector.Instance.Phase == RoundPhase.RoleSplit, 60f, "Round 1 not cleared");
            Assert.AreEqual(1, RunDirector.Instance.RoundsCleared);
            yield return WaitUntil(() => RunDirector.Instance.Shards.Has(0), 10f, "Shard I (Ember) not granted for round 1");

            human.ServerTeleport(new Vector2(79f, 33.5f));
            yield return WaitUntil(() => RunDirector.Instance.Phase == RoundPhase.Round2Medium, 10f, "Role split did not happen");
            Assert.AreEqual(PlayerRole.Attacker, human.Role);

            // The Defender starts with three traps, so keys 2-4 work without opening the chest.
            var defender = PlayerRegistry.All.First(p => p.Role == PlayerRole.Defender);
            var placer = defender.gameObject.GetComponent<LastDescent.Traps.TrapPlacer>();
            for (int i = 0; i < LastDescent.Traps.TrapPlacer.TrapSlotCount; i++)
                Assert.IsNotNull(placer.GetTrap(i), $"Defender trap slot {i + 1} is empty");

            // The bot Defender builds traps, then must be back on its weapon (placement mode blocks attacks).
            yield return WaitUntil(() => LastDescent.Traps.TrapRegistry.All.Count > 0, 40f, "Bot Defender built no trap");
            yield return new WaitForSeconds(1f);
            Assert.IsFalse(placer.BlocksAttack, "Bot Defender is stuck in trap placement mode and cannot attack");
        }

        [UnityTest, Timeout(420000)]
        public IEnumerator SoloRun_FullRunWithCheats_ReachesVictory()
        {
            SceneManager.LoadScene("Assets/_Project/Scenes/Game.unity");
            yield return WaitUntil(() => SessionService.Instance != null, 10f, "SessionService never appeared");
            Assert.IsTrue(SessionService.Instance.StartSoloWithBot());
            yield return WaitUntil(() => PlayerRegistry.All.Count == 2 && RunDirector.Instance && RunDirector.Instance.IsSpawned,
                10f, "Players or RunDirector missing");
            DebugCheats.SetGodMode(true);
            var human = PlayerRegistry.All.First(p => !p.IsBot);
            var bot = PlayerRegistry.All.First(p => p.IsBot);
            var run = RunDirector.Instance;

            // Round 1 (easy room) together.
            TeleportAll(new Vector2(54.5f, 33.5f));
            yield return ClearUntil(() => run.Phase == RoundPhase.RoleSplit, 60f, "Round 1 not cleared");

            // Role split: the human crosses corridor 2's entrance gate first → Attacker.
            human.ServerTeleport(new Vector2(79f, 33.5f));
            yield return WaitUntil(() => run.Phase == RoundPhase.Round2Medium, 10f, "Role split did not happen");
            Assert.AreEqual(PlayerRole.Attacker, human.Role);
            Assert.AreEqual(PlayerRole.Defender, bot.Role);

            // Round 2: attacker clears room 3 while the defender holds corridor 2; then the attacker walks on.
            yield return ClearUntil(() =>
            {
                human.ServerTeleport(new Vector2(116.5f, 33.5f));
                return run.Phase == RoundPhase.Round3Hard;
            }, 90f, "Round 2 did not finish");

            // Round 3: defender to corridor 3, attacker clears room 4 → shard III, reunion.
            bot.ServerTeleport(new Vector2(101f, 33.5f));
            yield return ClearUntil(() => run.Phase >= RoundPhase.Reunion, 90f, "Round 3 did not finish");
            // Shard II only once the Defender's corridor defenses ran their full count, whoever finishes first.
            yield return ClearUntil(() => run.Shards.Has(ShardRules.Arcane), 180f, "Corridor 3 defense never finished (no Shard II)");

            TeleportAll(new Vector2(144.5f, 33.5f));
            yield return WaitUntil(() => run.Phase >= RoundPhase.Trader, 10f, "Trader not reached");
            TeleportAll(new Vector2(162.5f, 33.5f));
            yield return WaitUntil(() => run.Phase >= RoundPhase.BossVestibule, 10f, "Vestibule not reached");

            // Boss gate opens only with 3 shards; keep trying to walk in.
            yield return ClearUntil(() =>
            {
                TeleportAll(new Vector2(178f, 33.5f));
                return run.Phase == RoundPhase.Round4Boss;
            }, 40f, "Boss room never started (missing shards?)", killEnemies: false);

            yield return new WaitForSeconds(3f); // let the intro play
            yield return ClearUntil(() => run.Phase == RoundPhase.Victory, 90f, "Boss fight did not end in victory");
            Debug.Log("[LD] Smoke: full run reached Victory.");
        }

        private static void TeleportAll(Vector2 at)
        {
            int i = 0;
            foreach (var p in PlayerRegistry.All) p.ServerTeleport(at + new Vector2(i++ * 1.2f, 0f));
        }

        // Repeats: kill every enemy (optional), wait, check the condition.
        private static IEnumerator ClearUntil(System.Func<bool> done, float seconds, string failure, bool killEnemies = true)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done())
            {
                if (Time.realtimeSinceStartup > end)
                    Assert.Fail($"{failure} (phase {RunDirector.Instance?.Phase})");
                int killed = killEnemies ? DebugCheats.KillAllEnemies() : 0;
                var g = Object.FindAnyObjectByType<LastDescent.Boss.Guardian>();
                Debug.Log($"[LD] Smoke: phase {RunDirector.Instance?.Phase}, killed {killed}, boss active {LastDescent.Boss.BossEncounter.IsActive}, " +
                          (g ? $"guardian alive {g.GetComponent<Health>()?.IsAlive} hp {g.GetComponent<Health>()?.Current} engaged {g.IsEngaged} armor {g.ArmorFraction}" : "no guardian"));
                yield return new WaitForSeconds(0.75f);
            }
        }

        private static IEnumerator WaitUntil(System.Func<bool> condition, float seconds, string failure)
        {
            float end = Time.realtimeSinceStartup + seconds;
            Debug.Log($"[LD] Smoke: waiting for '{failure}' (frame {Time.frameCount})");
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail(failure);
                yield return null;
            }
        }
    }
}
