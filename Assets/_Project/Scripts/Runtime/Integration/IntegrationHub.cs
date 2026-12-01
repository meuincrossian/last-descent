using LastDescent.CameraSystem;
using LastDescent.Core;
using LastDescent.FX;
using UnityEngine;
using BossHook = LastDescent.Boss.BossEncounter;
using FlowHook = LastDescent.Flow.BossEncounter;

namespace LastDescent.Integration
{
    /// <summary>
    /// Scene glue between features that were built independently and only know Core.
    /// One instance lives in the Game scene. It subscribes in OnEnable and cleans up in OnDisable,
    /// so a scene reload (run restart) starts from a clean slate.
    /// </summary>
    public class IntegrationHub : MonoBehaviour
    {
        [Header("Dungeon tremor after Round 1")]
        [SerializeField, Range(0f, 1f)] private float _tremorStrength = 0.8f;
        [SerializeField, Min(0f)] private float _tremorSeconds = 2.5f;

        private void OnEnable()
        {
            FlowHook.Requested += OnFlowRequestedBoss;
            BossHook.Defeated += OnBossDefeated;
            BossHook.IntroStarted += OnBossIntro;
            GameEvents.PhaseChanged += OnPhaseChanged;
        }

        private void OnDisable()
        {
            FlowHook.Requested -= OnFlowRequestedBoss;
            BossHook.Defeated -= OnBossDefeated;
            BossHook.IntroStarted -= OnBossIntro;
            GameEvents.PhaseChanged -= OnPhaseChanged;
        }

        // Flow (server) decided the boss fight starts → the Boss feature's Guardian starts it.
        private static void OnFlowRequestedBoss(Vector2 spawnPoint) => BossHook.Request();

        // Guardian died (server) → Flow drops Shard IV there and plays the Ancient Seal ending.
        private static void OnBossDefeated(Vector2 where) => FlowHook.ReportDefeated(where);

        // Every machine: frame the boss while it roars.
        private static void OnBossIntro(Vector2 focus, float seconds) => CameraShots.FocusAt(focus, seconds, 1f);

        // Every machine: the dungeon shifts right after the easy room (GDD round 1 "rung chuyển").
        private void OnPhaseChanged(RoundPhase previous, RoundPhase current)
        {
            if (previous == RoundPhase.Round1Easy && current == RoundPhase.RoleSplit)
                FXEvents.Tremor(_tremorStrength, _tremorSeconds);
        }
    }
}
