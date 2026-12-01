using LastDescent.Core;
using Unity.Cinemachine;
using UnityEngine;

namespace LastDescent.CameraSystem
{
    /// <summary>
    /// Switches the gameplay camera's <see cref="CinemachineConfiner2D"/> bounding shape to the
    /// <see cref="ConfinerZone"/> (room or corridor) the local player is in.
    /// </summary>
    public class RoomConfiner : MonoBehaviour
    {
        private static RoomConfiner _instance;

        [SerializeField] private CinemachineConfiner2D _confiner;

        private readonly ConfinerZoneTracker<ConfinerZone> _tracker = new();
        private GameObject _localPlayer;

        /// <summary>Zone currently confining the camera (null before the player spawns).</summary>
        public ConfinerZone Current => _tracker.Current;

        private void OnEnable()
        {
            _instance = this;
            GameEvents.LocalPlayerSpawned += OnLocalPlayerSpawned;
        }

        private void OnDisable()
        {
            if (_instance == this) _instance = null;
            GameEvents.LocalPlayerSpawned -= OnLocalPlayerSpawned;
        }

        /// <summary>Called by zones when any body enters. Only the local player counts.</summary>
        public static void ReportEnter(ConfinerZone zone, GameObject body)
        {
            if (_instance && body == _instance._localPlayer && _instance._tracker.Enter(zone)) _instance.Apply();
        }

        /// <summary>Called by zones when any body leaves.</summary>
        public static void ReportExit(ConfinerZone zone, GameObject body)
        {
            if (_instance && body == _instance._localPlayer && _instance._tracker.Exit(zone)) _instance.Apply();
        }

        /// <summary>Re-pick the zone from the player's position (spawn, teleport, cutscene end).</summary>
        public void Resync()
        {
            if (!_localPlayer) return;
            Vector2 p = _localPlayer.transform.position;
            ConfinerZone found = null;
            foreach (var z in ConfinerZone.All)
                if (z.Contains(p)) { found = z; break; }
            if (found && _tracker.Reset(found)) Apply();
        }

        private void OnLocalPlayerSpawned(GameObject player)
        {
            _localPlayer = player;
            Resync();
        }

        private void Apply()
        {
            if (!_confiner || !_tracker.Current) return;
            _confiner.BoundingShape2D = _tracker.Current.Shape;
            _confiner.InvalidateBoundingShapeCache();
        }
    }
}
