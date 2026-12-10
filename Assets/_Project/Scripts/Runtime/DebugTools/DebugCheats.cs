using System.Collections.Generic;
using LastDescent.Core;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.DebugTools
{
    /// <summary>
    /// Server-side cheats for the debug overlay (editor and development builds only). On a pure client they
    /// do nothing — run cheats from the host.
    /// </summary>
    public static class DebugCheats
    {
        private static readonly HashSet<Health> _godMode = new();

        /// <summary>Cheats are allowed in this build.</summary>
        public static bool Allowed => Debug.isDebugBuild;

        /// <summary>True when this machine may run cheats (server, allowed build).</summary>
        public static bool CanRun
        {
            get
            {
                var nm = NetworkManager.Singleton;
                return Allowed && nm && nm.IsServer;
            }
        }

        /// <summary>Whether god mode is on.</summary>
        public static bool GodMode { get; private set; }

        /// <summary>Add currency to every human player (bots too, harmless).</summary>
        public static void AddToAllPlayers(Currency currency, int amount)
        {
            if (!CanRun) return;
            foreach (var p in PlayerRegistry.All)
                if (p?.Wallet) p.Wallet.Add(currency, amount);
            GameEvents.RaiseNotify($"+{amount} {currency}", 1.5f);
        }

        /// <summary>Toggle damage immunity for every player.</summary>
        public static void SetGodMode(bool on)
        {
            if (!CanRun) return;
            GodMode = on;
            foreach (var h in _godMode) if (h) h.CanBeDamaged = null;
            _godMode.Clear();
            if (on)
            {
                foreach (var p in PlayerRegistry.All)
                {
                    if (!p?.Health) continue;
                    p.Health.CanBeDamaged = _ => false;
                    _godMode.Add(p.Health);
                }
            }
            GameEvents.RaiseNotify(on ? "God mode ON" : "God mode OFF", 1.5f);
        }

        /// <summary>Kill every living enemy (Health with Team.Enemy).</summary>
        public static int KillAllEnemies()
        {
            if (!CanRun) return 0;
            int killed = 0;
            foreach (var h in Object.FindObjectsByType<Health>())
            {
                if (h.Team != Team.Enemy || !h.IsAlive || !h.IsSpawned) continue;
                // The Guardian and its pylons wait in the boss room all run: only kill them during the fight.
                bool bossPart = h.GetComponent<LastDescent.Boss.Guardian>() || h.GetComponent<LastDescent.Boss.ArmorPylon>();
                if (bossPart && !LastDescent.Boss.BossEncounter.IsActive) continue;
                h.Kill();
                killed++;
            }
            DebugHooks.KillAllEnemies?.Invoke();
            GameEvents.RaiseNotify($"Killed {killed} enemies", 1.5f);
            return killed;
        }

        /// <summary>Ask Flow to jump to <paramref name="phase"/> through <see cref="DebugHooks.SkipToPhase"/>.</summary>
        public static bool SkipToPhase(RoundPhase phase)
        {
            if (!CanRun) return false;
            if (DebugHooks.SkipToPhase == null)
            {
                GameEvents.RaiseNotify("No phase-skip hook (Flow must set DebugHooks.SkipToPhase).", 3f);
                return false;
            }
            DebugHooks.SkipToPhase(phase);
            return true;
        }
    }
}
