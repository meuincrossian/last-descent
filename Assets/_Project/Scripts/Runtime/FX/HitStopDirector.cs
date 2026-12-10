using LastDescent.Core;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.FX
{
    /// <summary>
    /// Decides hit-stop for reported hits and calls <see cref="GameTime.HitStop"/>.
    /// Network-safe: GameTime only changes this machine's Time.timeScale for a few frames
    /// (NGO ticks on real time, the server's simulation is untouched). By default only hits
    /// dealt or taken by the LOCAL player freeze, so a client never stalls for the other
    /// player's fights. Note it briefly slows the local owner-authoritative movement too — feel only.
    /// </summary>
    public class HitStopDirector : SceneSingleton<HitStopDirector>
    {
        [SerializeField] private HitStopSettings _settings;

        /// <summary>Report a hit on <paramref name="target"/> (called by <see cref="HitFeedback"/>). Skipped under <see cref="PlayerOptions.ReduceMotion"/>.</summary>
        public static void Report(Health target, in DamageInfo info, bool killed)
        {
            if (!Instance || !target || PlayerOptions.ReduceMotion) return;
            var t = Instance._settings ? Instance._settings.Thresholds : HitStopThresholds.Default;
            float seconds = HitStopRules.Duration(t, info.Amount, target.Max, info.IsCritical, killed, InvolvesLocalPlayer(target, info));
            if (seconds > 0f) GameTime.HitStop(seconds);
        }

        private static bool InvolvesLocalPlayer(Health target, in DamageInfo info)
        {
            var nm = NetworkManager.Singleton;
            if (!nm || !nm.IsListening) return true; // offline test scenes
            if (info.SourceClientId == nm.LocalClientId) return true;
            return target.Team == Team.Player && target.IsOwner;
        }
    }
}
