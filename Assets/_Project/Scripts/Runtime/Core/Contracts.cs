using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastDescent.Core
{
    // Cross-system contracts. Each feature (player, traps, enemies, flow, boss, net) talks to the
    // others only through these types, Health/Wallet and GameEvents, so features compile and test alone.

    /// <summary>A player character (human or bot). Implemented by the Player feature.</summary>
    public interface IPlayerAvatar
    {
        /// <summary>The player object.</summary>
        GameObject gameObject { get; }
        /// <summary>Hit points.</summary>
        Health Health { get; }
        /// <summary>Gold and scrap.</summary>
        Wallet Wallet { get; }
        /// <summary>Current role (None until the split).</summary>
        PlayerRole Role { get; }
        /// <summary>NGO owner id (the host owns the bot).</summary>
        ulong OwnerClientId { get; }
        /// <summary>True for the AI teammate.</summary>
        bool IsBot { get; }
        /// <summary>Server: lock the role for the rest of the run (swaps skin, loadout rules).</summary>
        void ServerAssignRole(PlayerRole role);
        /// <summary>Server: move the player instantly (respawn, cutscene).</summary>
        void ServerTeleport(Vector2 position);
        /// <summary>Server: enable/disable control (cutscenes, downed state).</summary>
        void ServerSetControlEnabled(bool enabled);
    }

    /// <summary>Live list of player avatars on this machine (server and clients alike).</summary>
    public static class PlayerRegistry
    {
        private static readonly List<IPlayerAvatar> _all = new();

        /// <summary>Every registered player.</summary>
        public static IReadOnlyList<IPlayerAvatar> All => _all;
        /// <summary>Raised after a player registers.</summary>
        public static event Action<IPlayerAvatar> Added;
        /// <summary>Raised after a player unregisters.</summary>
        public static event Action<IPlayerAvatar> Removed;

        /// <summary>Call from OnNetworkSpawn.</summary>
        public static void Register(IPlayerAvatar p) { if (p != null && !_all.Contains(p)) { _all.Add(p); Added?.Invoke(p); } }
        /// <summary>Call from OnNetworkDespawn.</summary>
        public static void Unregister(IPlayerAvatar p) { if (_all.Remove(p)) Removed?.Invoke(p); }

        /// <summary>The player holding <paramref name="role"/>, or null.</summary>
        public static IPlayerAvatar WithRole(PlayerRole role)
        {
            foreach (var p in _all) if (p.Role == role) return p;
            return null;
        }

        /// <summary>Nearest living player to <paramref name="from"/>, or null.</summary>
        public static IPlayerAvatar NearestAlive(Vector2 from)
        {
            IPlayerAvatar best = null; float bestD = float.MaxValue;
            foreach (var p in _all)
            {
                if (p.Health == null || !p.Health.IsAlive) continue;
                float d = ((Vector2)p.gameObject.transform.position - from).sqrMagnitude;
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }

        /// <summary>Tests and scene unload.</summary>
        public static void Clear() { _all.Clear(); Added = null; Removed = null; }
    }

    /// <summary>How a spawn pillar behaves.</summary>
    public enum SpawnerMode : byte
    {
        /// <summary>Room fight: spawn the room's waves around the pillar; done when all are dead.</summary>
        RoomEncounter = 0,
        /// <summary>After the room is won: keep sending enemies down the corridor toward a goal (the seal core).</summary>
        CorridorPressure = 1,
        /// <summary>Boss room pylon: trickle of small enemies on a timer.</summary>
        BossPylon = 2,
    }

    /// <summary>A spawn pillar between rooms. Implemented by the Enemies feature, driven by Flow and Boss.</summary>
    public interface IEnemySpawner
    {
        /// <summary>Map room id this pillar belongs to (matches RoomController.roomId).</summary>
        int RoomId { get; }
        /// <summary>True while it is sending enemies.</summary>
        bool IsRunning { get; }
        /// <summary>Enemies spawned by this pillar that are still alive.</summary>
        int AliveCount { get; }
        /// <summary>Server: RoomEncounter finished (every wave spawned and killed).</summary>
        event Action<IEnemySpawner> EncounterCleared;
        /// <summary>Server: CorridorPressure finished its waves and they are all dead.</summary>
        event Action<IEnemySpawner> PressureCleared;
        /// <summary>Server: start. <paramref name="goal"/> is where corridor enemies walk to (may be null).</summary>
        void ServerBegin(SpawnerMode mode, Transform goal);
        /// <summary>Server: stop spawning for a while (the "pillar rests" rule).</summary>
        void ServerPause(float seconds);
        /// <summary>Server: stop for good; optionally kill what is alive.</summary>
        void ServerStop(bool killAlive);
        /// <summary>Server: escalate a running spawner (0 = base). Boss pylons use it at the 30 s mark.</summary>
        void ServerSetPressure(int level);
        /// <summary>Server: spawn <paramref name="count"/> extra enemies right now (boss Summon Pulse).</summary>
        void ServerBurst(int count);
    }

    /// <summary>Static list of pillars in the scene so Flow can find them by room id.</summary>
    public static class SpawnerRegistry
    {
        private static readonly List<IEnemySpawner> _all = new();
        /// <summary>All pillars.</summary>
        public static IReadOnlyList<IEnemySpawner> All => _all;
        /// <summary>Register (OnEnable / OnNetworkSpawn).</summary>
        public static void Register(IEnemySpawner s) { if (s != null && !_all.Contains(s)) _all.Add(s); }
        /// <summary>Unregister.</summary>
        public static void Unregister(IEnemySpawner s) => _all.Remove(s);
        /// <summary>Pillar of room <paramref name="roomId"/>, or null.</summary>
        public static IEnemySpawner ForRoom(int roomId)
        {
            foreach (var s in _all) if (s.RoomId == roomId) return s;
            return null;
        }
        /// <summary>Tests and scene unload.</summary>
        public static void Clear() => _all.Clear();
    }

    /// <summary>
    /// Area where the Defender may place traps (a corridor). Flow enables the active zone;
    /// the Traps feature only places inside an active zone.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class BuildZone : MonoBehaviour
    {
        private static readonly List<BuildZone> _all = new();

        [Tooltip("Corridor id (matches DoorController.corridorId).")]
        [SerializeField] private int _corridorId;
        [SerializeField] private bool _activeOnStart;

        private BoxCollider2D _area;

        /// <summary>Corridor id.</summary>
        public int CorridorId => _corridorId;
        /// <summary>Traps can be placed here right now.</summary>
        public bool IsActive { get; private set; }
        /// <summary>Raised when any zone turns on/off.</summary>
        public static event Action<BuildZone> ActiveChanged;

        private void Awake()
        {
            _area = GetComponent<BoxCollider2D>();
            _area.isTrigger = true;
            IsActive = _activeOnStart;
        }

        private void OnEnable() => _all.Add(this);
        private void OnDisable() => _all.Remove(this);

        /// <summary>Turn placement on/off for this zone (call on every machine, e.g. from a phase change).</summary>
        public void SetActive(bool active)
        {
            if (IsActive == active) return;
            IsActive = active;
            ActiveChanged?.Invoke(this);
        }

        /// <summary>True if <paramref name="point"/> lies inside this zone.</summary>
        public bool Contains(Vector2 point) => _area && _area.OverlapPoint(point);

        /// <summary>True if <paramref name="point"/> is inside any active zone.</summary>
        public static bool CanBuildAt(Vector2 point)
        {
            foreach (var z in _all) if (z.IsActive && z.Contains(point)) return true;
            return false;
        }

        /// <summary>Zone for <paramref name="corridorId"/>, or null.</summary>
        public static BuildZone ForCorridor(int corridorId)
        {
            foreach (var z in _all) if (z._corridorId == corridorId) return z;
            return null;
        }
    }
}

namespace LastDescent.Core
{
    /// <summary>
    /// A player component that can stop the weapon from firing, e.g. the Defender's trap tool while a trap is
    /// selected (left click places the trap instead of attacking).
    /// </summary>
    public interface IAttackBlocker
    {
        /// <summary>True while attacks must not fire.</summary>
        bool BlocksAttack { get; }
    }

    /// <summary>
    /// The player's own skill on Shift (HUD design): the Attacker dashes, the Defender raises a virtual armor.
    /// The HUD shows the active one with its cooldown.
    /// </summary>
    public interface IPlayerSkill
    {
        /// <summary>Short name for the HUD ("Dash", "Armor").</summary>
        string SkillName { get; }
        /// <summary>True if this skill is the one Shift triggers for the player's current role.</summary>
        bool IsCurrent { get; }
        /// <summary>Seconds until it can be used again (0 = ready). Valid on the owner and the server.</summary>
        float CooldownRemaining { get; }
        /// <summary>Full cooldown in seconds.</summary>
        float CooldownDuration { get; }
        /// <summary>True while the skill's effect is running (dash i-frames, armor up).</summary>
        bool IsActive { get; }
    }
}
