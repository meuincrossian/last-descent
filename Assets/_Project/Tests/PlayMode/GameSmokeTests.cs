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

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (NetworkManager.Singleton) NetworkManager.Singleton.Shutdown();
            yield return null;
            if (NetworkManager.Singleton) Object.Destroy(NetworkManager.Singleton.gameObject);
            yield return null;
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator SoloRun_BootsSpawnsAndClearsEasyRoom()
        {
            SceneManager.LoadScene("Assets/_Project/Scenes/Game.unity");
            yield return WaitUntil(() => SessionService.Instance != null, 10f, "SessionService never appeared");

            Assert.IsTrue(SessionService.Instance.StartSoloWithBot(), "StartSoloWithBot returned false");
            yield return WaitUntil(() => PlayerRegistry.All.Count == 2, 10f, "Expected human + bot players");
            Assert.AreEqual(1, PlayerRegistry.All.Count(p => p.IsBot), "Exactly one bot expected");

            yield return WaitUntil(() => RunDirector.Instance && RunDirector.Instance.IsSpawned, 10f, "RunDirector not spawned");
            Assert.AreEqual(RoundPhase.Lobby, RunDirector.Instance.Phase);

            // Walk both players into the easy room → gates close, the room pillar starts.
            foreach (var p in PlayerRegistry.All) p.ServerTeleport(Room2Center + Random.insideUnitCircle);
            yield return WaitUntil(() => RunDirector.Instance.Phase == RoundPhase.Round1Easy, 10f, "Round 1 did not start");
            yield return WaitUntil(() => Object.FindObjectsByType<Enemies.Enemy>(FindObjectsSortMode.None).Length > 0,
                10f, "No enemy spawned in the easy room");

            // Clear it with the debug cheat until the director moves on.
            float until = Time.realtimeSinceStartup + 60f;
            while (RunDirector.Instance.Phase == RoundPhase.Round1Easy && Time.realtimeSinceStartup < until)
            {
                DebugCheats.KillAllEnemies();
                yield return new WaitForSeconds(0.5f);
            }
            Assert.AreNotEqual(RoundPhase.Round1Easy, RunDirector.Instance.Phase, "Easy room never cleared");
            Debug.Log($"[LD] Smoke: phase after easy room = {RunDirector.Instance.Phase}");
        }

        private static IEnumerator WaitUntil(System.Func<bool> condition, float seconds, string failure)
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
