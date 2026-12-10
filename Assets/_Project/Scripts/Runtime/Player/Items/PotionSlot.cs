using System;
using LastDescent.Core;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>
    /// The potions a player carries (up to <see cref="MaxCarried"/>, default 2). Q drinks one (heals a fraction of
    /// max HP). Another potion cannot be picked up or bought while the slot is full.
    /// </summary>
    public class PotionSlot : PlayerAbility
    {
        [SerializeField] private PotionDefinition _startingPotion;
        [Tooltip("Resolves the synced potion id on clients (falls back to the starting potion).")]
        [SerializeField] private ItemDatabase _itemDatabase;
        [Tooltip("Most potions a player may carry at once (design: 2).")]
        [SerializeField, Min(1)] private int _maxCarried = PotionRules.MaxCarried;

        private readonly NetworkVariable<FixedString64Bytes> _potionId = new();
        private readonly NetworkVariable<byte> _count = new();

        /// <summary>True if a potion is carried.</summary>
        public bool HasPotion => Count > 0;
        /// <summary>Potions carried now (synced).</summary>
        public int Count => _potionId.Value.IsEmpty ? 0 : _count.Value;
        /// <summary>Most potions this player may carry.</summary>
        public int MaxCarried => _maxCarried;
        /// <summary>True when no more potions fit (the trader refuses with "Full").</summary>
        public bool IsFull => PotionRules.IsFull(Count, _maxCarried);
        /// <summary>The carried potion (null if none).</summary>
        public PotionDefinition Potion => Resolve(_potionId.Value);
        /// <summary>Raised on every machine when a potion is gained or used (also when only the count changes). Arg: potion or null. Read <see cref="Count"/> for the number.</summary>
        public event Action<PotionDefinition> PotionChanged;
        /// <summary>Raised on every machine after drinking. Arg: HP restored.</summary>
        public event Action<float> Drank;

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            _potionId.OnValueChanged += OnChanged;
            _count.OnValueChanged += OnCountChanged;
            if (IsServer && _startingPotion)
            {
                _potionId.Value = new FixedString64Bytes(_startingPotion.Id);
                _count.Value = 1;
            }
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();
            _potionId.OnValueChanged -= OnChanged;
            _count.OnValueChanged -= OnCountChanged;
        }

        /// <inheritdoc/>
        protected override void Bind(IPlayerIntent intent) => intent.UsePotionPressed += OnUsePressed;
        /// <inheritdoc/>
        protected override void Unbind(IPlayerIntent intent) => intent.UsePotionPressed -= OnUsePressed;

        /// <summary>Server: add a potion. False if the slot is already full (<see cref="IsFull"/>).</summary>
        public bool ServerTryAdd(PotionDefinition potion)
        {
            if (!IsServer || !potion || !PotionRules.CanAdd(Count, _maxCarried)) return false;
            int next = Count + 1;
            _potionId.Value = new FixedString64Bytes(potion.Id);
            _count.Value = (byte)next;
            return true;
        }

        private void OnUsePressed()
        {
            var h = Avatar.Health;
            if (Avatar.CanAct && PotionRules.CanDrink(Count, h.Current, h.Max)) DrinkRpc();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void DrinkRpc() => ServerDrink();

        /// <summary>Server: drink one carried potion if it would heal. Returns true if drunk.</summary>
        public bool ServerDrink()
        {
            var h = Avatar.Health;
            var potion = Potion;
            if (!IsServer || !potion || !PotionRules.CanDrink(Count, h.Current, h.Max)) return false;
            float amount = PotionRules.HealAmount(potion.HealFraction, h.Current, h.Max);
            h.Heal(amount);
            int left = Count - 1;
            _count.Value = (byte)Mathf.Max(0, left);
            if (left <= 0) _potionId.Value = default;
            DrankRpc(amount);
            return true;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void DrankRpc(float amount) => Drank?.Invoke(amount);

        private PotionDefinition Resolve(FixedString64Bytes id)
        {
            if (id.IsEmpty) return null;
            string s = id.ToString();
            if (_itemDatabase && _itemDatabase.Get(s) is PotionDefinition p) return p;
            return _startingPotion && _startingPotion.Id == s ? _startingPotion : null;
        }

        private void OnChanged(FixedString64Bytes previous, FixedString64Bytes value) => PotionChanged?.Invoke(Resolve(value));
        private void OnCountChanged(byte previous, byte value) => PotionChanged?.Invoke(Resolve(_potionId.Value));
    }
}
