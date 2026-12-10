using System;
using UnityEngine;

namespace LastDescent.Core
{
    /// <summary>
    /// Global, presentation-facing events. Gameplay raises them on every machine
    /// (after the network has synced the change); UI, FX, audio and the debug overlay listen.
    /// The real UI (built by a teammate) only needs this class plus per-component events
    /// such as <see cref="Health.Changed"/> and <see cref="Wallet.Changed"/>.
    /// </summary>
    public static class GameEvents
    {
        /// <summary>Run phase changed. Args: previous, current.</summary>
        public static event Action<RoundPhase, RoundPhase> PhaseChanged;
        /// <summary>A player's role was assigned. Args: player object, role.</summary>
        public static event Action<GameObject, PlayerRole> RoleAssigned;
        /// <summary>A local player object spawned (owner == this machine). Arg: player object.</summary>
        public static event Action<GameObject> LocalPlayerSpawned;
        /// <summary>Seal shard collected. Args: shard index 0..3, total collected.</summary>
        public static event Action<int, int> ShardCollected;
        /// <summary>Seal core HP changed. Args: current, max.</summary>
        public static event Action<float, float> SealCoreChanged;
        /// <summary>Boss armor changed. Args: armor fraction 0..1, active pylons.</summary>
        public static event Action<float, int> BossArmorChanged;
        /// <summary>A player went down. Args: player object.</summary>
        public static event Action<GameObject> PlayerDowned;
        /// <summary>Revive progress. Args: downed player, progress 0..1 (negative = cancelled).</summary>
        public static event Action<GameObject, float> ReviveProgress;
        /// <summary>Short message for the screen (role split, door locked…). Args: text, seconds.</summary>
        public static event Action<string, float> Notify;
        /// <summary>Camera/world shake request. Args: world position, strength 0..1.</summary>
        public static event Action<Vector2, float> ShakeRequested;
        /// <summary>The run ended. Arg: true = victory.</summary>
        public static event Action<bool> RunEnded;

        /// <summary>Raise <see cref="PhaseChanged"/>.</summary>
        public static void RaisePhaseChanged(RoundPhase previous, RoundPhase current) => PhaseChanged?.Invoke(previous, current);
        /// <summary>Raise <see cref="RoleAssigned"/>.</summary>
        public static void RaiseRoleAssigned(GameObject player, PlayerRole role) => RoleAssigned?.Invoke(player, role);
        /// <summary>Raise <see cref="LocalPlayerSpawned"/>.</summary>
        public static void RaiseLocalPlayerSpawned(GameObject player) => LocalPlayerSpawned?.Invoke(player);
        /// <summary>Raise <see cref="ShardCollected"/>.</summary>
        public static void RaiseShardCollected(int index, int total) => ShardCollected?.Invoke(index, total);
        /// <summary>Raise <see cref="SealCoreChanged"/>.</summary>
        public static void RaiseSealCoreChanged(float current, float max) => SealCoreChanged?.Invoke(current, max);
        /// <summary>Raise <see cref="BossArmorChanged"/>.</summary>
        public static void RaiseBossArmorChanged(float fraction, int activePylons) => BossArmorChanged?.Invoke(fraction, activePylons);
        /// <summary>Raise <see cref="PlayerDowned"/>.</summary>
        public static void RaisePlayerDowned(GameObject player) => PlayerDowned?.Invoke(player);
        /// <summary>Raise <see cref="ReviveProgress"/>.</summary>
        public static void RaiseReviveProgress(GameObject player, float progress) => ReviveProgress?.Invoke(player, progress);
        /// <summary>Raise <see cref="Notify"/>.</summary>
        public static void RaiseNotify(string text, float seconds = 2.5f) => Notify?.Invoke(text, seconds);
        /// <summary>Raise <see cref="ShakeRequested"/>.</summary>
        public static void RaiseShake(Vector2 position, float strength) => ShakeRequested?.Invoke(position, strength);
        /// <summary>Raise <see cref="RunEnded"/>.</summary>
        public static void RaiseRunEnded(bool victory) => RunEnded?.Invoke(victory);

        /// <summary>Drop every listener (called when the game scene unloads, and by tests).</summary>
        public static void ClearAll()
        {
            PhaseChanged = null; RoleAssigned = null; LocalPlayerSpawned = null; ShardCollected = null;
            SealCoreChanged = null; BossArmorChanged = null; PlayerDowned = null; ReviveProgress = null;
            Notify = null; ShakeRequested = null; RunEnded = null;
        }
    }
}
