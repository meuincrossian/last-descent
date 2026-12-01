using System;
using System.Collections.Generic;
using LastDescent.Core;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Traps
{
    /// <summary>
    /// The Defender's build tool, on the player object. Active only while the player's role is Defender.
    /// The owner reads <see cref="IPlayerIntent"/> (slots 1–6 / scroll pick a trap, primary places,
    /// secondary sells, interact upgrades the trap under the cursor) and shows a local ghost; the server
    /// validates every request (role, build zone, free cell, no wall, scrap) and spawns/sells/upgrades.
    /// </summary>
    [DisallowMultipleComponent]
    public class TrapPlacer : NetworkBehaviour
    {
        /// <summary>What a request was for (used in results).</summary>
        public enum BuildAction : byte { Place = 0, Sell = 1, Upgrade = 2 }

        [SerializeField] private TrapLoadout _loadout;
        [Tooltip("Size of the blocker check per cell (walls, cover, obstacles, doors).")]
        [SerializeField, Range(0.1f, 1f)] private float _blockerProbe = 0.8f;

        private IPlayerAvatar _avatar;
        private Wallet _wallet;
        private IntentBinding _intent;
        private PlacementGhost _ghost;
        private int _slot;
        private bool _grantedStartScrap;
        private BuildResult _preview = BuildResult.NoTrapSelected;
        private readonly List<Vector2Int> _cells = new();

        /// <summary>Owner: selected slot changed. Args: 1-based slot, trap (may be null).</summary>
        public event Action<int, TrapDefinition> SelectedSlotChanged;
        /// <summary>Owner: preview validity changed. Args: valid, reason.</summary>
        public event Action<bool, BuildResult> PlacementValidityChanged;
        /// <summary>Owner: an action failed for lack of scrap. Args: action, scrap needed.</summary>
        public event Action<BuildAction, int> NotEnoughScrap;
        /// <summary>Owner: the server answered a request. Args: action, result.</summary>
        public event Action<BuildAction, BuildResult> ActionResult;

        /// <summary>Trap loadout (slots 1..6).</summary>
        public TrapLoadout Loadout => _loadout;
        /// <summary>Selected slot, 1-based.</summary>
        public int SelectedSlot => _slot + 1;
        /// <summary>Selected trap, or null.</summary>
        public TrapDefinition Selected => _loadout ? _loadout.Get(_slot) : null;
        /// <summary>Current preview result (owner).</summary>
        public BuildResult Preview => _preview;
        /// <summary>True while this player is the Defender.</summary>
        public bool IsDefender => _avatar != null && _avatar.Role == PlayerRole.Defender;

        private void Awake()
        {
            _avatar = GetComponent<IPlayerAvatar>();
            _wallet = GetComponent<Wallet>();
            _intent = new IntentBinding(gameObject, Subscribe, Unsubscribe);
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            if (_avatar == null) _avatar = GetComponent<IPlayerAvatar>();
            if (!_wallet) _wallet = _avatar?.Wallet;
            if (IsServer)
            {
                GameEvents.RoleAssigned += OnRoleAssigned;
                if (IsDefender) GrantStartingScrap();
            }
            if (IsOwner && (_avatar == null || !_avatar.IsBot) && _loadout)
                _ghost = PlacementGhost.Create(_loadout.CursorSprite);
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            GameEvents.RoleAssigned -= OnRoleAssigned;
            _intent.Release();
            if (_ghost) Destroy(_ghost.gameObject);
            _ghost = null;
        }

        private void Update()
        {
            if (!IsSpawned || !IsOwner) return;
            _intent.Refresh();
            if (!IsDefender || _intent.Current == null) { if (_ghost) _ghost.Hide(); return; }

            var anchor = GridMath.WorldToCell(_intent.Current.PointerWorld);
            var result = Validate(Selected, anchor);
            if (result != _preview)
            {
                _preview = result;
                PlacementValidityChanged?.Invoke(result == BuildResult.Ok, result);
            }
            if (_ghost) _ghost.Show(Selected, anchor, result == BuildResult.Ok);
        }

        // ---------- Public API (owner; used by input and by the bot) ----------

        /// <summary>Owner: choose a 1-based slot.</summary>
        public void SelectSlot(int slot1Based)
        {
            if (!_loadout || _loadout.Count == 0) return;
            int index = Mathf.Clamp(slot1Based - 1, 0, _loadout.Count - 1);
            if (index == _slot) return;
            _slot = index;
            SelectedSlotChanged?.Invoke(SelectedSlot, Selected);
        }

        /// <summary>Owner: move the selection by <paramref name="step"/> slots (wraps).</summary>
        public void CycleSlot(int step)
        {
            if (!_loadout || _loadout.Count == 0 || step == 0) return;
            int n = _loadout.Count;
            SelectSlot((((_slot + step) % n) + n) % n + 1);
        }

        /// <summary>Owner: ask the server to place the selected trap at <paramref name="world"/>.</summary>
        public void RequestPlace(Vector2 world)
        {
            if (!IsDefender) return;
            var anchor = GridMath.WorldToCell(world);
            var local = Validate(Selected, anchor);
            if (local == BuildResult.NotEnoughScrap) { RaiseResult(BuildAction.Place, local); return; }
            PlaceRpc(_slot, anchor.x, anchor.y);
        }

        /// <summary>Owner: ask the server to sell the trap under <paramref name="world"/>.</summary>
        public void RequestSell(Vector2 world)
        {
            if (!IsDefender) return;
            var c = GridMath.WorldToCell(world);
            if (TrapRegistry.At(c)) SellRpc(c.x, c.y);
        }

        /// <summary>Owner: ask the server to upgrade the trap under <paramref name="world"/>.</summary>
        public void RequestUpgrade(Vector2 world)
        {
            if (!IsDefender) return;
            var c = GridMath.WorldToCell(world);
            if (TrapRegistry.At(c)) UpgradeRpc(c.x, c.y);
        }

        /// <summary>Validate placing <paramref name="definition"/> at <paramref name="anchor"/> with what this machine knows.</summary>
        public BuildResult Validate(TrapDefinition definition, Vector2Int anchor)
        {
            GridMath.Cells(anchor, definition ? definition.Footprint : null, _cells);
            return PlacementRules.Validate(
                _avatar?.Role ?? PlayerRole.None,
                definition && definition.Prefab,
                _wallet ? _wallet.Scrap : 0,
                definition ? definition.ScrapCost : 0,
                _cells,
                c => BuildZone.CanBuildAt(GridMath.CellCenter(c)),
                TrapRegistry.IsOccupied,
                IsBlocked);
        }

        private bool IsBlocked(Vector2Int cell) =>
            Physics2D.OverlapBox(GridMath.CellCenter(cell), Vector2.one * _blockerProbe, 0f, Layers.MovementBlockers);

        // ---------- Server ----------

        [Rpc(SendTo.Server)]
        private void PlaceRpc(int slot, int x, int y)
        {
            var def = _loadout ? _loadout.Get(slot) : null;
            var anchor = new Vector2Int(x, y);
            var result = Validate(def, anchor);
            if (result == BuildResult.Ok && (!_wallet || !_wallet.TrySpend(Currency.Scrap, def.ScrapCost))) result = BuildResult.NotEnoughScrap;
            if (result == BuildResult.Ok)
            {
                var go = Instantiate(def.Prefab, GridMath.CellCenter(anchor), Quaternion.identity);
                go.GetComponent<NetworkObject>().Spawn(true);
                go.GetComponent<Trap>().ServerInit(OwnerClientId, def.ScrapCost);
            }
            ResultRpc(BuildAction.Place, result, def ? def.ScrapCost : 0);
        }

        [Rpc(SendTo.Server)]
        private void SellRpc(int x, int y)
        {
            var trap = TrapRegistry.At(new Vector2Int(x, y));
            var result = !IsDefender ? BuildResult.NotDefender : trap ? BuildResult.Ok : BuildResult.NoTrapHere;
            if (result == BuildResult.Ok) trap.ServerSell(_wallet);
            ResultRpc(BuildAction.Sell, result, 0);
        }

        [Rpc(SendTo.Server)]
        private void UpgradeRpc(int x, int y)
        {
            var trap = TrapRegistry.At(new Vector2Int(x, y));
            BuildResult result;
            int cost = 0;
            if (!IsDefender) result = BuildResult.NotDefender;
            else if (!trap) result = BuildResult.NoTrapHere;
            else
            {
                cost = trap.NextUpgradeCost(_loadout ? _loadout.Rules : null);
                result = trap.ServerUpgrade(_wallet, _loadout ? _loadout.Rules : null);
            }
            ResultRpc(BuildAction.Upgrade, result, cost);
        }

        [Rpc(SendTo.Owner)]
        private void ResultRpc(BuildAction action, BuildResult result, int cost)
        {
            RaiseResult(action, result, cost);
        }

        private void RaiseResult(BuildAction action, BuildResult result, int cost = -1)
        {
            if (result == BuildResult.NotEnoughScrap)
                NotEnoughScrap?.Invoke(action, cost >= 0 ? cost : Selected ? Selected.ScrapCost : 0);
            ActionResult?.Invoke(action, result);
        }

        private void OnRoleAssigned(GameObject player, PlayerRole role)
        {
            if (player == gameObject && role == PlayerRole.Defender) GrantStartingScrap();
        }

        private void GrantStartingScrap()
        {
            if (_grantedStartScrap || !_wallet || !_loadout || !_loadout.Rules) return;
            _grantedStartScrap = true;
            _wallet.Add(Currency.Scrap, _loadout.Rules.StartingScrap);
        }

        // ---------- Intent wiring ----------

        private void Subscribe(IPlayerIntent i)
        {
            i.SlotSelected += SelectSlot;
            i.SlotCycled += CycleSlot;
            i.PrimaryPressed += OnPrimary;
            i.SecondaryPressed += OnSecondary;
            i.InteractPressed += OnInteract;
        }

        private void Unsubscribe(IPlayerIntent i)
        {
            i.SlotSelected -= SelectSlot;
            i.SlotCycled -= CycleSlot;
            i.PrimaryPressed -= OnPrimary;
            i.SecondaryPressed -= OnSecondary;
            i.InteractPressed -= OnInteract;
        }

        private void OnPrimary() { if (_intent.Current != null) RequestPlace(_intent.Current.PointerWorld); }
        private void OnSecondary() { if (_intent.Current != null) RequestSell(_intent.Current.PointerWorld); }
        private void OnInteract() { if (_intent.Current != null) RequestUpgrade(_intent.Current.PointerWorld); }
    }
}
