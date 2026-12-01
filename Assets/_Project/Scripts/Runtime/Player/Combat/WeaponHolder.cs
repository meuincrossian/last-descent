using System;
using LastDescent.Core;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>
    /// Two weapon slots (F swaps) and the energy pool guns spend. Slots are synced by item id and resolved
    /// through an <see cref="ItemDatabase"/> on every machine. Picking up a weapon fills an empty slot, otherwise
    /// replaces the active one and drops the old weapon as a <see cref="WeaponPickup"/>.
    /// </summary>
    public class WeaponHolder : PlayerAbility
    {
        /// <summary>Number of weapon slots.</summary>
        public const int SlotCount = 2;

        [Tooltip("Resolves synced weapon ids. Must contain every weapon a player can hold.")]
        [SerializeField] private ItemDatabase _itemDatabase;
        [SerializeField] private WeaponDefinition[] _startingWeapons = new WeaponDefinition[SlotCount];
        [Tooltip("Loadout given when this player becomes the Defender (empty = keep current weapons).")]
        [SerializeField] private WeaponDefinition[] _defenderLoadout = Array.Empty<WeaponDefinition>();
        [Tooltip("Networked prefab with a WeaponPickup, spawned when a weapon is replaced.")]
        [SerializeField] private WeaponPickup _weaponPickupPrefab;
        [SerializeField, Min(0)] private int _maxEnergy = 200;
        [SerializeField, Min(0)] private int _startEnergy = 200;

        private readonly NetworkVariable<FixedString64Bytes> _slot0 = new();
        private readonly NetworkVariable<FixedString64Bytes> _slot1 = new();
        private readonly NetworkVariable<byte> _active = new();
        private readonly NetworkVariable<int> _energy = new();
        private readonly NetworkVariable<int> _maxEnergyVar = new();

        private readonly Weapon[] _weapons = new Weapon[SlotCount];

        /// <summary>Current energy.</summary>
        public int Energy => _energy.Value;
        /// <summary>Energy cap.</summary>
        public int MaxEnergy => _maxEnergyVar.Value;
        /// <summary>Index of the active slot.</summary>
        public int ActiveSlot => _active.Value;
        /// <summary>The weapon in the active slot (may be null).</summary>
        public Weapon ActiveWeapon => _weapons[Mathf.Clamp(_active.Value, 0, SlotCount - 1)];
        /// <summary>Data of the active weapon (may be null).</summary>
        public WeaponDefinition ActiveDefinition => ActiveWeapon?.Definition;
        /// <summary>The item database used to resolve ids.</summary>
        public ItemDatabase Database => _itemDatabase;

        /// <summary>Raised on every machine when a slot or the active slot changes.</summary>
        public event Action WeaponsChanged;
        /// <summary>Raised on every machine when energy changes. Args: current, max.</summary>
        public event Action<int, int> EnergyChanged;

        /// <summary>Weapon in <paramref name="slot"/> (null if empty).</summary>
        public Weapon GetWeapon(int slot) => slot >= 0 && slot < SlotCount ? _weapons[slot] : null;

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            _slot0.OnValueChanged += OnSlotChanged;
            _slot1.OnValueChanged += OnSlotChanged;
            _active.OnValueChanged += OnActiveChanged;
            _energy.OnValueChanged += OnEnergyChanged;
            _maxEnergyVar.OnValueChanged += OnEnergyChanged;
            Avatar.RoleChanged += OnRoleChanged;

            if (IsServer)
            {
                _maxEnergyVar.Value = _maxEnergy;
                _energy.Value = Mathf.Min(_startEnergy, _maxEnergy);
                for (int i = 0; i < SlotCount && i < _startingWeapons.Length; i++) SetSlot(i, _startingWeapons[i]);
            }
            RebuildAll();
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();
            _slot0.OnValueChanged -= OnSlotChanged;
            _slot1.OnValueChanged -= OnSlotChanged;
            _active.OnValueChanged -= OnActiveChanged;
            _energy.OnValueChanged -= OnEnergyChanged;
            _maxEnergyVar.OnValueChanged -= OnEnergyChanged;
            Avatar.RoleChanged -= OnRoleChanged;
        }

        /// <inheritdoc/>
        protected override void Bind(IPlayerIntent intent) => intent.SwapWeaponPressed += OnSwapPressed;
        /// <inheritdoc/>
        protected override void Unbind(IPlayerIntent intent) => intent.SwapWeaponPressed -= OnSwapPressed;

        private void OnSwapPressed()
        {
            if (Avatar.CanAct) SwapRpc();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SwapRpc() => ServerSwap();

        /// <summary>Server: switch to the other slot if it holds a weapon.</summary>
        public void ServerSwap()
        {
            if (!IsServer) return;
            int other = (_active.Value + 1) % SlotCount;
            if (_weapons[other] != null) _active.Value = (byte)other;
        }

        /// <summary>True if at least one slot is empty.</summary>
        public bool HasEmptySlot => FirstEmptySlot() >= 0;

        /// <summary>
        /// Server: take a weapon. Fills an empty slot (and switches to it), or replaces the active weapon and
        /// drops the old one as a pickup. Returns false only for null.
        /// </summary>
        public bool ServerReceive(WeaponDefinition weapon)
        {
            if (!IsServer || !weapon) return false;
            int empty = FirstEmptySlot();
            if (empty >= 0)
            {
                SetSlot(empty, weapon);
                _active.Value = (byte)empty;
                return true;
            }
            int slot = _active.Value;
            var old = _weapons[slot]?.Definition;
            SetSlot(slot, weapon);
            if (old) ServerDropWeapon(old, (Vector2)transform.position + UnityEngine.Random.insideUnitCircle * 0.6f);
            return true;
        }

        /// <summary>Server: add (or remove) energy, clamped to the cap.</summary>
        public void ServerAddEnergy(int amount)
        {
            if (!IsServer) return;
            _energy.Value = EnergyRules.Add(_energy.Value, amount, _maxEnergyVar.Value);
        }

        /// <summary>True if energy is below the cap.</summary>
        public bool NeedsEnergy => _energy.Value < _maxEnergyVar.Value;

        /// <summary>Server: pay <paramref name="cost"/> energy. Returns false if not affordable.</summary>
        public bool ServerSpendEnergy(int cost)
        {
            if (!IsServer || !EnergyRules.CanAfford(_energy.Value, cost)) return false;
            _energy.Value = EnergyRules.Spend(_energy.Value, cost);
            return true;
        }

        /// <summary>Server: replace both slots (role loadouts, debug).</summary>
        public void ServerSetLoadout(params WeaponDefinition[] weapons)
        {
            if (!IsServer) return;
            for (int i = 0; i < SlotCount; i++) SetSlot(i, weapons != null && i < weapons.Length ? weapons[i] : null);
            _active.Value = 0;
        }

        private void ServerDropWeapon(WeaponDefinition weapon, Vector2 position)
        {
            if (!_weaponPickupPrefab) return;
            var pickup = Instantiate(_weaponPickupPrefab, position, Quaternion.identity);
            pickup.ServerSetWeapon(weapon);
            pickup.NetworkObject.Spawn(true);
        }

        private void OnRoleChanged(PlayerRole role)
        {
            if (IsServer && role == PlayerRole.Defender && _defenderLoadout != null && _defenderLoadout.Length > 0)
                ServerSetLoadout(_defenderLoadout);
        }

        private int FirstEmptySlot()
        {
            for (int i = 0; i < SlotCount; i++) if (_weapons[i] == null && Slot(i).Value.IsEmpty) return i;
            return -1;
        }

        private NetworkVariable<FixedString64Bytes> Slot(int i) => i == 0 ? _slot0 : _slot1;

        private void SetSlot(int i, WeaponDefinition weapon)
        {
            Slot(i).Value = weapon ? new FixedString64Bytes(weapon.Id) : default;
            Rebuild(i, weapon);
            WeaponsChanged?.Invoke();
        }

        private void RebuildAll()
        {
            for (int i = 0; i < SlotCount; i++) Rebuild(i, Resolve(Slot(i).Value));
            WeaponsChanged?.Invoke();
            EnergyChanged?.Invoke(_energy.Value, _maxEnergyVar.Value);
        }

        private void Rebuild(int i, WeaponDefinition weapon)
        {
            if (_weapons[i]?.Definition == weapon) return;
            _weapons[i] = weapon ? weapon.CreateRuntime() : null;
        }

        private WeaponDefinition Resolve(FixedString64Bytes id)
        {
            if (id.IsEmpty) return null;
            string s = id.ToString();
            if (_itemDatabase && _itemDatabase.Get(s) is WeaponDefinition w) return w;
            foreach (var start in _startingWeapons) if (start && start.Id == s) return start;
            foreach (var d in _defenderLoadout) if (d && d.Id == s) return d;
            Debug.LogWarning($"[Player] Unknown weapon id '{s}'. Add it to the player's ItemDatabase.", this);
            return null;
        }

        private void OnSlotChanged(FixedString64Bytes previous, FixedString64Bytes value)
        {
            if (IsServer) return; // server already rebuilt in SetSlot
            RebuildAll();
        }

        private void OnActiveChanged(byte previous, byte value) => WeaponsChanged?.Invoke();
        private void OnEnergyChanged(int previous, int value) => EnergyChanged?.Invoke(_energy.Value, _maxEnergyVar.Value);
    }
}
