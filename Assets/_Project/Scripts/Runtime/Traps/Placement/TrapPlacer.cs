using System;
using System.Collections.Generic;
using LastDescent.Core;
using LastDescent.Player;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Traps
{
    /// <summary>
    /// The Defender's build tool, on the player object. Simple controls: the Defender's bar is
    /// <c>[1] weapon  [2] trap  [3] sticky bomb  [4] slow net</c>. Key 2 takes the trap out; pressing 2 again switches
    /// between the two trap kinds (spikes and crossbow tower to start; the Trader can swap them —
    /// this component is an <see cref="IItemReceiver"/> for <see cref="TrapDefinition"/>). Space / left click places it
    /// on the cell straight in front of the Defender. Traps cost mana (the Defender's energy), not gold, and can also be
    /// built anywhere free in the boss room during the boss fight.
    /// Reach (playtest 3, GP-02): a trap may only go on one of the 3 cells in front of the Defender (the neighbour
    /// in its 8-way facing, from <see cref="PlayerMotor.LastMoveDirection"/>, and the two beside it); the ghost snaps
    /// to the front cell nearest the pointer and the 8 surrounding cells are drawn with the front 3 bright.
    /// A placement costs gold and recharges that slot for <see cref="TrapDefinition.PlaceCooldown"/> seconds.
    /// The owner shows a local ghost; the server validates every request (reach, role, build zone, free cell, gold, cooldown).
    /// </summary>
    [DisallowMultipleComponent]
    public class TrapPlacer : NetworkBehaviour, IAttackBlocker, IItemReceiver
    {
        /// <summary>Number of trap kinds carried (both on key 2).</summary>
        public const int TrapSlotCount = 2;
        /// <summary>What a request was for (used in results).</summary>
        public enum BuildAction : byte { Place = 0 }

        [Tooltip("Catalog: rules, ghost cursor, and the traps a bot Defender starts with (first three).")]
        [SerializeField] private TrapLoadout _loadout;
        [Tooltip("Resolves synced trap ids on every machine (the global item database).")]
        [SerializeField] private ItemDatabase _itemDatabase;
        [Tooltip("Size of the blocker check per cell (walls, cover, obstacles, doors).")]
        [SerializeField, Range(0.1f, 1f)] private float _blockerProbe = 0.8f;
        [Tooltip("Server reach check: how far (units) the Defender's synced position may be off from the owner's (network lag).")]
        [SerializeField, Range(0f, 0.9f)] private float _reachTolerance = 0.45f;

        // 8-way facing (GridMath.Neighbours index), written by the owner from the motor's last move direction.
        // Starts at 6 (down), matching PlayerMotor.LastMoveDirection's default.
        private readonly NetworkVariable<byte> _facing = new(6,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        private readonly NetworkVariable<FixedString64Bytes> _trap0 = new();
        private readonly NetworkVariable<FixedString64Bytes> _trap1 = new();
        private readonly NetworkVariable<FixedString64Bytes> _trap2 = new();
        private readonly TrapDefinition[] _traps = new TrapDefinition[TrapSlotCount];
        private readonly double[] _readyAt = new double[TrapSlotCount];

        private IPlayerAvatar _avatar;
        private Wallet _wallet;
        private WeaponHolder _weapons; // its energy pool is the Defender's mana
        private PlayerMotor _motor;
        private IntentBinding _intent;
        private PlacementGhost _ghost;
        private int _slot = -1; // -1 = weapon in hand, 0..1 = trap kind
        private int _lastTrap;  // key 2 from the weapon takes out the trap used last
        private bool _grantedStart;
        private BuildResult _preview = BuildResult.NoTrapSelected;
        private readonly List<Vector2Int> _cells = new();

        /// <summary>Owner: selection changed. Args: HUD key (1 = weapon, 2-4 = trap), trap (null for the weapon).</summary>
        public event Action<int, TrapDefinition> SelectedSlotChanged;
        /// <summary>Owner: preview validity changed. Args: valid, reason.</summary>
        public event Action<bool, BuildResult> PlacementValidityChanged;
        /// <summary>Owner: a placement failed for lack of gold. Args: action, gold needed.</summary>
        public event Action<BuildAction, int> NotEnoughScrap;
        /// <summary>Owner: the server answered a request. Args: action, result.</summary>
        public event Action<BuildAction, BuildResult> ActionResult;
        /// <summary>Every machine: a trap slot's content changed.</summary>
        public event Action TrapsChanged;

        /// <summary>Trap catalog and rules.</summary>
        public TrapLoadout Loadout => _loadout;
        /// <summary>Selected HUD key: 1 = weapon, 2 = a trap.</summary>
        public int SelectedSlot => _slot >= 0 ? 2 : 1;
        /// <summary>Trap kind key 2 gives (the one in hand, else the one used last).</summary>
        public int CurrentTrapIndex => _slot >= 0 ? _slot : _lastTrap;
        /// <summary>Selected trap, or null when the weapon is in hand.</summary>
        public TrapDefinition Selected => _slot >= 0 ? _traps[_slot] : null;
        /// <summary>Current preview result (owner).</summary>
        public BuildResult Preview => _preview;
        /// <summary>8-way facing used for trap reach (index into <see cref="GridMath.Neighbours"/>). Synced from the owner.</summary>
        public int ReachFacing => _facing.Value;
        /// <summary>Grid cell the Defender stands in (this machine's view of its position).</summary>
        public Vector2Int Cell => GridMath.WorldToCell(transform.position);
        /// <summary>True while this player is the Defender.</summary>
        public bool IsDefender => _avatar != null && _avatar.Role == PlayerRole.Defender;
        /// <inheritdoc/>
        public bool BlocksAttack => IsDefender && _slot >= 0;

        /// <summary>Trap in slot <paramref name="index"/> (0..2), or null.</summary>
        public TrapDefinition GetTrap(int index) => index >= 0 && index < TrapSlotCount ? _traps[index] : null;

        /// <summary>Seconds until slot <paramref name="index"/> (0..2) can place again. Owner and server.</summary>
        public float CooldownRemaining(int index) =>
            index >= 0 && index < TrapSlotCount ? Mathf.Max(0f, (float)(_readyAt[index] - NetworkTime)) : 0f;

        /// <summary>Full recharge of slot <paramref name="index"/> (0..2).</summary>
        public float CooldownDuration(int index) => GetTrap(index) ? GetTrap(index).PlaceCooldown : 0f;

        private double NetworkTime => IsSpawned ? NetworkManager.ServerTime.Time : Time.timeAsDouble;

        private void Awake()
        {
            _avatar = GetComponent<IPlayerAvatar>();
            _wallet = GetComponent<Wallet>();
            _weapons = GetComponent<WeaponHolder>();
            _motor = GetComponent<PlayerMotor>();
            _intent = new IntentBinding(gameObject, Subscribe, Unsubscribe);
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            if (_avatar == null) _avatar = GetComponent<IPlayerAvatar>();
            if (!_wallet) _wallet = _avatar?.Wallet;
            _trap0.OnValueChanged += OnTrapIdChanged;
            _trap1.OnValueChanged += OnTrapIdChanged;
            _trap2.OnValueChanged += OnTrapIdChanged;
            ResolveAll();
            if (IsServer)
            {
                GameEvents.RoleAssigned += OnRoleAssigned;
                if (IsDefender) GrantStart();
            }
            if (IsOwner && (_avatar == null || !_avatar.IsBot) && _loadout)
                _ghost = PlacementGhost.Create(_loadout.CursorSprite);
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            GameEvents.RoleAssigned -= OnRoleAssigned;
            _trap0.OnValueChanged -= OnTrapIdChanged;
            _trap1.OnValueChanged -= OnTrapIdChanged;
            _trap2.OnValueChanged -= OnTrapIdChanged;
            _intent.Release();
            if (_ghost) Destroy(_ghost.gameObject);
            _ghost = null;
        }

        private void Update()
        {
            if (!IsSpawned || !IsOwner) return;
            _intent.Refresh();
            if (_motor)
            {
                var facing = (byte)GridMath.Direction8(_motor.LastMoveDirection, _facing.Value);
                if (facing != _facing.Value) _facing.Value = facing;
            }
            if (!IsDefender || _intent.Current == null || Selected == null) { if (_ghost) _ghost.Hide(); return; }
            var center = Cell;
            var anchor = GridMath.NearestFrontCell(center, ReachFacing, AimPoint());
            var result = Validate(_slot, anchor);
            if (result != _preview)
            {
                _preview = result;
                PlacementValidityChanged?.Invoke(result == BuildResult.Ok, result);
            }
            if (_ghost) _ghost.Show(Selected, anchor, result == BuildResult.Ok, center, ReachFacing);
        }

        // ---------- Public API (owner; used by input and by the bot) ----------

        /// <summary>
        /// Owner: key 2 takes out a trap (the last one used); key 2 again switches to the other trap kind.
        /// Any other key puts the trap away (1 = weapon, 3-4 = gadgets).
        /// </summary>
        public void SelectSlot(int key)
        {
            if (!IsDefender) return;
            if (key != 2) { SetSelection(-1); return; }
            int start = _slot >= 0 ? _slot + 1 : _lastTrap;
            for (int n = 0; n < TrapSlotCount; n++)
            {
                int i = (start + n) % TrapSlotCount;
                if (_traps[i] != null) { SetSelection(i); return; }
            }
        }

        /// <summary>Owner: the point the trap goes to — straight ahead for a human (keyboard play), the pointer for the bot.</summary>
        private Vector2 AimPoint()
        {
            if (_avatar != null && _avatar.IsBot && _intent.Current != null) return _intent.Current.PointerWorld;
            Vector2 dir = GridMath.Neighbours[ReachFacing];
            return (Vector2)transform.position + dir;
        }

        /// <summary>Owner: move the selection by <paramref name="step"/> over weapon + filled trap slots (wraps).</summary>
        public void CycleSlot(int step)
        {
            if (!IsDefender || step == 0) return;
            int i = _slot;
            for (int n = 0; n < TrapSlotCount + 1; n++)
            {
                i += step > 0 ? 1 : -1;
                if (i >= TrapSlotCount) i = -1;
                if (i < -1) i = TrapSlotCount - 1;
                if (i == -1 || _traps[i] != null) { SetSelection(i); return; }
            }
        }

        /// <summary>Owner: put the trap away and take the weapon back (right click).</summary>
        public void CancelPlacement() => SetSelection(-1);

        /// <summary>
        /// Owner: ask the server to place the selected trap on the front cell nearest <paramref name="world"/>
        /// (the pointer for a human, the target cell for the bot).
        /// </summary>
        public void RequestPlace(Vector2 world)
        {
            if (!IsDefender || _slot < 0) return;
            int facing = ReachFacing;
            var anchor = GridMath.NearestFrontCell(Cell, facing, world);
            var local = Validate(_slot, anchor);
            if (local == BuildResult.NotEnoughEnergy || local == BuildResult.OnCooldown) { RaiseResult(BuildAction.Place, local); return; }
            PlaceRpc(_slot, anchor.x, anchor.y, (byte)facing);
        }

        /// <summary>
        /// Server reach rule: <paramref name="anchor"/> must be a front cell for facing <paramref name="facing"/>
        /// (the owner's view, at most one 45° step from the synced <see cref="ReachFacing"/>) of a cell within
        /// the reach tolerance of this machine's position of the Defender.
        /// </summary>
        public bool InReach(Vector2Int anchor, int facing)
        {
            if (facing < 0 || facing > 7 || GridMath.DirectionSteps(facing, ReachFacing) > 1) return false;
            Vector2 pos = transform.position;
            float t = _reachTolerance;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                    if (GridMath.IsFrontCell(GridMath.WorldToCell(pos + new Vector2(sx * t, sy * t)), facing, anchor)) return true;
            return GridMath.IsFrontCell(Cell, facing, anchor);
        }

        /// <summary>Validate placing slot <paramref name="index"/>'s trap at <paramref name="anchor"/> with what this machine knows.</summary>
        public BuildResult Validate(int index, Vector2Int anchor)
        {
            var definition = GetTrap(index);
            GridMath.Cells(anchor, definition ? definition.Footprint : null, _cells);
            var result = PlacementRules.Validate(
                _avatar?.Role ?? PlayerRole.None,
                definition && definition.Prefab,
                Mana,
                ManaCost(definition),
                _cells,
                c => BuildZone.CanBuildAt(GridMath.CellCenter(c)) || InBossFight(),
                TrapRegistry.IsOccupied,
                IsBlocked);
            if (result == BuildResult.NotEnoughScrap) return BuildResult.NotEnoughEnergy; // traps are paid with mana
            if (result == BuildResult.Ok && CooldownRemaining(index) > 0f) return BuildResult.OnCooldown;
            return result;
        }

        /// <inheritdoc/>
        /// <remarks>Server. A trap goes into the first empty slot, else replaces the selected (or first) one.</remarks>
        public bool TryReceive(ItemDefinition item)
        {
            if (!IsServer || item is not TrapDefinition trap) return false;
            int index = Array.IndexOf(_traps, null);
            if (index < 0) index = Mathf.Max(0, _slot);
            SetTrap(index, trap);
            return true;
        }

        /// <summary>Server: put <paramref name="trap"/> (or nothing) in slot <paramref name="index"/> (0-based), e.g. to restore a rejoining Defender.</summary>
        public void ServerSetTrap(int index, TrapDefinition trap)
        {
            if (IsServer && index >= 0 && index < TrapSlotCount) SetTrap(index, trap);
        }

        /// <summary>Mana (energy) a placement of <paramref name="trap"/> costs: its price, paid in mana instead of gold.</summary>
        public static int ManaCost(TrapDefinition trap) => trap ? trap.Price : 0;

        private int Mana => _weapons ? _weapons.Energy : 0;

        // The boss room has no build corridor: during the fight the Defender may build on any free cell.
        private static bool InBossFight() =>
            LastDescent.Flow.RunDirector.Instance && LastDescent.Flow.RunDirector.Instance.Phase == RoundPhase.Round4Boss;

        private bool IsBlocked(Vector2Int cell) =>
            Physics2D.OverlapBox(GridMath.CellCenter(cell), Vector2.one * _blockerProbe, 0f, Layers.MovementBlockers);

        private void SetSelection(int index)
        {
            if (index == _slot) return;
            _slot = index;
            if (index >= 0) _lastTrap = index;
            _preview = BuildResult.NoTrapSelected;
            SelectedSlotChanged?.Invoke(SelectedSlot, Selected);
        }

        // ---------- Server ----------

        [Rpc(SendTo.Server)]
        private void PlaceRpc(int index, int x, int y, byte facing)
        {
            var def = GetTrap(index);
            var anchor = new Vector2Int(x, y);
            var result = InReach(anchor, facing) ? Validate(index, anchor) : BuildResult.NotInReach;
            if (result == BuildResult.Ok && (!_weapons || !_weapons.ServerSpendEnergy(ManaCost(def)))) result = BuildResult.NotEnoughEnergy;
            if (result == BuildResult.Ok)
            {
                var go = Instantiate(def.Prefab, GridMath.CellCenter(anchor), Quaternion.identity);
                go.GetComponent<NetworkObject>().Spawn(true);
                go.GetComponent<Trap>().ServerInit(OwnerClientId, def.Price);
                _readyAt[index] = NetworkTime + def.PlaceCooldown;
            }
            ResultRpc(BuildAction.Place, result, def ? def.Price : 0, index, result == BuildResult.Ok ? _readyAt[index] : 0d);
        }

        [Rpc(SendTo.Owner)]
        private void ResultRpc(BuildAction action, BuildResult result, int cost, int index, double readyAt)
        {
            if (readyAt > 0d && index >= 0 && index < TrapSlotCount) _readyAt[index] = readyAt;
            RaiseResult(action, result, cost);
            // Trap down: take the weapon back so the Defender can fight what is coming (playtest 1: players stayed
            // stuck in placement mode, where attacks are blocked, and could not hit enemies rushing them).
            if (action == BuildAction.Place && result == BuildResult.Ok) SetSelection(-1);
        }

        private void RaiseResult(BuildAction action, BuildResult result, int cost = -1)
        {
            if (result == BuildResult.NotEnoughScrap)
                NotEnoughScrap?.Invoke(action, cost >= 0 ? cost : Selected ? Selected.Price : 0);
            ActionResult?.Invoke(action, result);
        }

        private void OnRoleAssigned(GameObject player, PlayerRole role)
        {
            if (player == gameObject && role == PlayerRole.Defender) GrantStart();
        }

        // Starting gold and the first three catalog traps for the Defender (human or bot), so keys 2-4 work at once;
        // the defense chest and the Trader swap them for others. (Playtest 1: empty slots read as "can't place".)
        private void GrantStart()
        {
            if (_grantedStart) return;
            _grantedStart = true;
            if (_wallet && _loadout && _loadout.Rules) _wallet.Add(Currency.Gold, _loadout.Rules.StartingScrap);
            if (_loadout)
                for (int i = 0; i < TrapSlotCount; i++)
                    if (_traps[i] == null) SetTrap(i, _loadout.Get(i));
        }

        private NetworkVariable<FixedString64Bytes> SlotVar(int i) => i switch { 0 => _trap0, 1 => _trap1, _ => _trap2 };

        private void SetTrap(int index, TrapDefinition trap)
        {
            SlotVar(index).Value = trap ? new FixedString64Bytes(trap.Id) : default;
            _traps[index] = trap;
            _readyAt[index] = 0d;
            TrapsChanged?.Invoke();
        }

        private void OnTrapIdChanged(FixedString64Bytes previous, FixedString64Bytes value)
        {
            if (IsServer) return; // the server set _traps directly
            ResolveAll();
        }

        private void ResolveAll()
        {
            for (int i = 0; i < TrapSlotCount; i++) _traps[i] = Resolve(SlotVar(i).Value);
            if (_slot >= 0 && _traps[_slot] == null) SetSelection(-1);
            TrapsChanged?.Invoke();
        }

        private TrapDefinition Resolve(FixedString64Bytes id)
        {
            if (id.IsEmpty) return null;
            string s = id.ToString();
            if (_itemDatabase && _itemDatabase.Get(s) is TrapDefinition t) return t;
            if (_loadout)
                for (int i = 0; i < _loadout.Count; i++)
                    if (_loadout.Get(i) && _loadout.Get(i).Id == s) return _loadout.Get(i);
            return null;
        }

        // ---------- Intent wiring ----------

        private void Subscribe(IPlayerIntent i)
        {
            i.SlotSelected += SelectSlot;
            i.SlotCycled += CycleSlot;
            i.PrimaryPressed += OnPrimary;
            i.SecondaryPressed += CancelPlacement;
        }

        private void Unsubscribe(IPlayerIntent i)
        {
            i.SlotSelected -= SelectSlot;
            i.SlotCycled -= CycleSlot;
            i.PrimaryPressed -= OnPrimary;
            i.SecondaryPressed -= CancelPlacement;
        }

        private void OnPrimary() { if (_intent.Current != null) RequestPlace(AimPoint()); }
    }
}
