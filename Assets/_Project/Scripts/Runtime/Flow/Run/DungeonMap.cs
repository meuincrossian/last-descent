using AncientDungeon;
using UnityEngine;

namespace LastDescent.Flow
{
    /// <summary>
    /// Scene references of the art-pack map (gates, rooms, key points) with lookups by id.
    /// Filled by <c>FlowSceneWiring</c>; falls back to a scene search if left empty.
    /// On Awake it switches every room to <see cref="RoomController.ExternalEncounter"/> and
    /// disables the pack's auto-opening boss vestibule trigger (Flow owns both).
    /// </summary>
    public class DungeonMap : MonoBehaviour
    {
        [Header("Map")]
        [SerializeField] private DoorController[] _doors = new DoorController[0];
        [SerializeField] private RoomController[] _rooms = new RoomController[0];
        [SerializeField] private Collider2D _bossVestibule;

        [Header("Points")]
        [SerializeField] private Transform _playerStart;
        [SerializeField] private Transform _attackChestPoint;
        [SerializeField] private Transform _defenseChestPoint;
        [Tooltip("Where the Defender is put if they slipped past the split gate.")]
        [SerializeField] private Transform _defenderCorridorPoint;
        [SerializeField] private Transform _bossSpawn;
        [SerializeField] private Transform _altarPoint;
        [SerializeField] private Transform _projectionPoint;

        /// <summary>Every gate, index = bit in the synced door mask.</summary>
        public DoorController[] Doors => _doors;
        /// <summary>Lobby spawn.</summary>
        public Transform PlayerStart => _playerStart;
        /// <summary>Attack chest drop point (room 3, past the split gate).</summary>
        public Transform AttackChestPoint => _attackChestPoint;
        /// <summary>Defense chest drop point (corridor 2).</summary>
        public Transform DefenseChestPoint => _defenseChestPoint;
        /// <summary>Corridor-2 point on the Defender side of the split gate.</summary>
        public Transform DefenderCorridorPoint => _defenderCorridorPoint;
        /// <summary>Guardian spawn.</summary>
        public Transform BossSpawn => _bossSpawn;
        /// <summary>Sealed altar in the boss room.</summary>
        public Transform AltarPoint => _altarPoint;
        /// <summary>Wall spot for the map projection.</summary>
        public Transform ProjectionPoint => _projectionPoint;

        private void Awake()
        {
            if (_doors == null || _doors.Length == 0)
                _doors = FindObjectsByType<DoorController>(FindObjectsInactive.Include);
            if (_rooms == null || _rooms.Length == 0)
                _rooms = FindObjectsByType<RoomController>(FindObjectsInactive.Include);

            foreach (var room in _rooms) if (room) room.ExternalEncounter = true;
            foreach (var trigger in FindObjectsByType<BossVestibuleTrigger>(FindObjectsInactive.Include))
            {
                trigger.enabled = false;
                if (!_bossVestibule) _bossVestibule = trigger.GetComponent<Collider2D>();
            }
        }

        /// <summary>Gate of corridor <paramref name="corridorId"/> on <paramref name="side"/> ("entrance"/"exit").</summary>
        public DoorController Door(int corridorId, string side)
        {
            foreach (var d in _doors)
                if (d && d.corridorId == corridorId && d.side == side) return d;
            return null;
        }

        /// <summary>The boss gate.</summary>
        public DoorController BossGate
        {
            get { foreach (var d in _doors) if (d && d.isBoss) return d; return null; }
        }

        /// <summary>Index of <paramref name="door"/> in <see cref="Doors"/>, or -1.</summary>
        public int IndexOf(DoorController door) => door ? System.Array.IndexOf(_doors, door) : -1;

        /// <summary>Room by map id, or null.</summary>
        public RoomController Room(int roomId)
        {
            foreach (var r in _rooms) if (r && r.roomId == roomId) return r;
            return null;
        }

        /// <summary>True if <paramref name="point"/> is inside room <paramref name="roomId"/>.</summary>
        public bool IsInRoom(int roomId, Vector2 point)
        {
            var room = Room(roomId);
            return room && room.TryGetComponent<Collider2D>(out var c) && c.OverlapPoint(point);
        }

        /// <summary>True if <paramref name="point"/> is inside the boss vestibule.</summary>
        public bool IsInVestibule(Vector2 point) => _bossVestibule && _bossVestibule.OverlapPoint(point);

        /// <summary>Centre of room <paramref name="roomId"/> (zero if missing).</summary>
        public Vector2 RoomCenter(int roomId)
        {
            var room = Room(roomId);
            return room && room.TryGetComponent<Collider2D>(out var c) ? (Vector2)c.bounds.center : Vector2.zero;
        }

        /// <summary>Pillar transform of room <paramref name="roomId"/> (falls back to the room centre).</summary>
        public Vector2 PillarPosition(int roomId)
        {
            var room = Room(roomId);
            if (room && room.spawner) return room.spawner.position;
            return RoomCenter(roomId);
        }

        /// <summary>Show the "after boss" props of the boss room (portal, chest). Local, call on every machine.</summary>
        public void RevealAfterBoss()
        {
            foreach (var r in _rooms)
                if (r && r.kind == "boss" && r.revealAfterBoss != null)
                    foreach (var go in r.revealAfterBoss) if (go) go.SetActive(true);
        }

        /// <summary>Builder use: assign every reference.</summary>
        public void EditorSet(DoorController[] doors, RoomController[] rooms, Collider2D vestibule, Transform playerStart,
            Transform attackChest, Transform defenseChest, Transform defenderPoint, Transform bossSpawn,
            Transform altar, Transform projection)
        {
            _doors = doors; _rooms = rooms; _bossVestibule = vestibule; _playerStart = playerStart;
            _attackChestPoint = attackChest; _defenseChestPoint = defenseChest; _defenderCorridorPoint = defenderPoint;
            _bossSpawn = bossSpawn; _altarPoint = altar; _projectionPoint = projection;
        }
    }
}
