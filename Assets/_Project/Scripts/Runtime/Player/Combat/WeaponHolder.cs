using System;
using LastDescent.Core;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>
    /// Three weapon slots and the energy (mana) pool advanced weapons spend (HUD design: keys 1-2-3, R cycles).
    /// Slot 1 holds the basic starting weapon and is never replaced, so a player out of energy can still fight.
    /// Slots are synced by item id and resolved through an <see cref="ItemDatabase"/> on every machine. Picking up
    /// a weapon fills an empty slot, otherwise replaces the active advanced weapon and drops the old one.
    /// The Defender uses only slot 1 (keys 2-4 are traps).
    /// </summary>
    public class WeaponHolder : PlayerAbility
    {
        /// <summary>Number of weapon slots.</summary>
        public const int SlotCount = 3;

        [Tooltip("Resolves synced weapon ids. Must contain every weapon a player can hold.")]
        [SerializeField] private ItemDatabase _itemDatabase;
        [SerializeField] private WeaponDefinition[] _startingWeapons = new WeaponDefinition[SlotCount];
        [Tooltip("Loadout given when this player becomes the Defender (empty = keep current weapons).")]
        [SerializeField] private WeaponDefinition[] _defenderLoadout = Array.Empty<WeaponDefinition>();
        [Tooltip("Networked prefab with a WeaponPickup, spawned when a weapon is replaced.")]
        [SerializeField] private WeaponPickup _weaponPickupPrefab;
        [SerializeField, Min(0)] private int _maxEnergy = 180;
        [Tooltip("Damage bonus per Trader upgrade level (0.5 = +50% per level).")]
        [SerializeField, Min(0f)] private float _upgradeDamagePerLevel = 0.5f;
        [SerializeField, Min(0)] private int _startEnergy = 180;
        [Tooltip("Energy regained per second while below the cap, so a gun user is never left unable to shoot.")]
        [SerializeField, Min(0f)] private float _energyRegenPerSecond = 5f;
        [Tooltip("The Defender's energy is its mana (traps, sticky bomb, slow net): cap and regen once it is the Defender.")]
        [SerializeField, Min(1)] private int _defenderMaxMana = 100;
        [SerializeField, Min(0f)] private float _defenderManaRegenPerSecond = 4f;

        private readonly NetworkVariable<FixedString64Bytes> _slot0 = new();
        private readonly NetworkVariable<FixedString64Bytes> _slot1 = new();
        private readonly NetworkVariable<FixedString64Bytes> _slot2 = new();
        private readonly NetworkVariable<byte> _active = new();
        private readonly NetworkVariable<byte> _level0 = new();
        private readonly NetworkVariable<byte> _level1 = new();
        private readonly NetworkVariable<byte> _level2 = new();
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
            _slot2.OnValueChanged += OnSlotChanged;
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
            _slot2.OnValueChanged -= OnSlotChanged;
            _active.OnValueChanged -= OnActiveChanged;
            _energy.OnValueChanged -= OnEnergyChanged;
            _maxEnergyVar.OnValueChanged -= OnEnergyChanged;
            Avatar.RoleChanged -= OnRoleChanged;
        }

        /// <inheritdoc/>
        protected override void Bind(IPlayerIntent intent)
        {
            intent.SwapWeaponPressed += OnSwapPressed;
            intent.SlotSelected += OnSlotSelected;
        }

        /// <inheritdoc/>
        protected override void Unbind(IPlayerIntent intent)
        {
            intent.SwapWeaponPressed -= OnSwapPressed;
            intent.SlotSelected -= OnSlotSelected;
        }

        private void OnSwapPressed()
        {
            if (Avatar.CanAct && Avatar.Role != PlayerRole.Defender) SwapRpc();
        }

        // Number bar. Attacker: 1 gun, 2 sword (3 = bomb, GrenadeThrower). Defender: 1 its weapon (2 = trap, TrapPlacer;
        // 3-4 = gadgets, GrenadeThrower). Before the role split keys 1-3 pick the three weapon slots.
        private void OnSlotSelected(int slot1Based)
        {
            if (!Avatar.CanAct) return;
            if (Avatar.Role == PlayerRole.Defender) { if (slot1Based == 1) SelectRpc(0); return; }
            int max = Avatar.Role == PlayerRole.Attacker ? AttackerWeaponSlots : SlotCount;
            if (slot1Based >= 1 && slot1Based <= max) SelectRpc((byte)(slot1Based - 1));
        }

        /// <summary>The Attacker carries two weapons: slot 0 = gun (key 1), slot 1 = sword (key 2).</summary>
        public const int AttackerWeaponSlots = 2;

        /// <summary>Attacker slot for <paramref name="weapon"/>: guns go to key 1, melee to key 2.</summary>
        public static int AttackerSlotFor(WeaponDefinition weapon) => weapon && weapon.IsRanged ? 0 : 1;

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SwapRpc() => ServerSwap();

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SelectRpc(byte slot) => ServerSelect(slot);

        /// <summary>Server: switch to the next slot that holds a weapon.</summary>
        public void ServerSwap()
        {
            if (!IsServer) return;
            for (int step = 1; step < SlotCount; step++)
            {
                int next = (_active.Value + step) % SlotCount;
                if (_weapons[next] != null) { _active.Value = (byte)next; return; }
            }
        }

        /// <summary>Server: make <paramref name="slot"/> (0-based) active if it holds a weapon.</summary>
        public void ServerSelect(int slot)
        {
            if (IsServer && slot >= 0 && slot < SlotCount && _weapons[slot] != null) _active.Value = (byte)slot;
        }

        /// <summary>True if a pickup can go into an empty slot (the Defender has only one).</summary>
        public bool HasEmptySlot => Avatar && Avatar.Role == PlayerRole.Defender ? _weapons[0] == null : FirstEmptySlot() >= 0;

        /// <summary>
        /// Server: take a weapon. Fills an empty slot (and switches to it), or replaces the active advanced weapon
        /// (slot 2 if the basic weapon is in hand) and drops the old one as a pickup. The Defender only swaps its
        /// single weapon. Returns false only for null.
        /// </summary>
        public bool ServerReceive(WeaponDefinition weapon)
        {
            if (!IsServer || !weapon) return false;
            bool defender = Avatar.Role == PlayerRole.Defender;
            if (Avatar.Role == PlayerRole.Attacker)
            {
                // Fixed bar: a gun always lands on key 1, a sword on key 2 (the old one is dropped).
                int fixedSlot = AttackerSlotFor(weapon);
                var replaced = _weapons[fixedSlot]?.Definition;
                SetSlot(fixedSlot, weapon);
                _active.Value = (byte)fixedSlot;
                if (replaced) ServerDropWeapon(replaced, (Vector2)transform.position + UnityEngine.Random.insideUnitCircle * 0.6f);
                return true;
            }
            int empty = defender ? (_weapons[0] == null ? 0 : -1) : FirstEmptySlot();
            if (empty >= 0)
            {
                SetSlot(empty, weapon);
                _active.Value = (byte)empty;
                return true;
            }
            int slot = defender ? 0 : Mathf.Max(1, (int)_active.Value);
            var old = _weapons[slot]?.Definition;
            SetSlot(slot, weapon);
            if (old) ServerDropWeapon(old, (Vector2)transform.position + UnityEngine.Random.insideUnitCircle * 0.6f);
            return true;
        }

        /// <summary>Trader upgrades on slot <paramref name="slot"/> (0 = none). Synced.</summary>
        public int UpgradeLevel(int slot) => slot >= 0 && slot < SlotCount ? Level(slot).Value : 0;

        /// <summary>Damage bonus fraction per upgrade level.</summary>
        public float UpgradeDamagePerLevel => _upgradeDamagePerLevel;

        /// <summary>Server: one more upgrade on the active weapon. The level resets when the slot gets another weapon.</summary>
        public void ServerUpgradeActive()
        {
            if (!IsServer || ActiveWeapon == null) return;
            var level = Level(Mathf.Clamp(_active.Value, 0, SlotCount - 1));
            level.Value = (byte)(level.Value + 1);
            ApplyLevel(_active.Value);
        }

        /// <summary>Server: add (or remove) energy, clamped to the cap.</summary>
        public void ServerAddEnergy(int amount)
        {
            if (!IsServer) return;
            _energy.Value = EnergyRules.Add(_energy.Value, amount, _maxEnergyVar.Value);
        }

        private float _energyRegenCarry;

        private void Update()
        {
            if (!IsServer || !IsSpawned || _energy.Value >= _maxEnergyVar.Value) { _energyRegenCarry = 0f; return; }
            float rate = Avatar && Avatar.Role == PlayerRole.Defender ? _defenderManaRegenPerSecond : _energyRegenPerSecond;
            _energyRegenCarry = EnergyRules.Regen(_energyRegenCarry, rate, Time.deltaTime, out int whole);
            if (whole > 0) ServerAddEnergy(whole);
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

        /// <summary>Server: replace every slot (role loadouts, debug).</summary>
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
            if (!IsServer) return;
            if (role == PlayerRole.Defender)
            {
                _maxEnergyVar.Value = _defenderMaxMana;
                _energy.Value = _defenderMaxMana;
            }
            if (role == PlayerRole.Attacker) ServerArrangeAttackerBar();
            if (role == PlayerRole.Defender && _defenderLoadout != null && _defenderLoadout.Length > 0)
                ServerSetLoadout(_defenderLoadout);
        }

        // Attacker: put the first gun on key 1 and the first melee weapon on key 2; anything else is dropped.
        private void ServerArrangeAttackerBar()
        {
            WeaponDefinition gun = null, melee = null;
            var extra = new System.Collections.Generic.List<WeaponDefinition>();
            for (int i = 0; i < SlotCount; i++)
            {
                var d = _weapons[i]?.Definition;
                if (!d) continue;
                if (d.IsRanged && !gun) gun = d;
                else if (!d.IsRanged && !melee) melee = d;
                else extra.Add(d);
            }
            SetSlot(0, gun);
            SetSlot(1, melee);
            SetSlot(2, null);
            _active.Value = (byte)(gun ? 0 : 1);
            foreach (var d in extra) ServerDropWeapon(d, (Vector2)transform.position + UnityEngine.Random.insideUnitCircle * 0.6f);
        }

        private int FirstEmptySlot()
        {
            for (int i = 0; i < SlotCount; i++) if (_weapons[i] == null && Slot(i).Value.IsEmpty) return i;
            return -1;
        }

        private NetworkVariable<FixedString64Bytes> Slot(int i) => i switch { 0 => _slot0, 1 => _slot1, _ => _slot2 };
        private NetworkVariable<byte> Level(int i) => i switch { 0 => _level0, 1 => _level1, _ => _level2 };

        private void ApplyLevel(int i)
        {
            if (_weapons[i] != null) _weapons[i].DamageMultiplier = 1f + _upgradeDamagePerLevel * Level(i).Value;
            WeaponsChanged?.Invoke();
        }

        private void SetSlot(int i, WeaponDefinition weapon)
        {
            Slot(i).Value = weapon ? new FixedString64Bytes(weapon.Id) : default;
            Level(i).Value = 0; // a new weapon starts un-upgraded
            Rebuild(i, weapon);
            ApplyLevel(i);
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
