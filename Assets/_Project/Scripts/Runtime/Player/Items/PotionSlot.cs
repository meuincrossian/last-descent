using System;
using LastDescent.Core;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>
    /// The single potion a player carries. Q drinks it (heals a fraction of max HP). A second potion
    /// cannot be picked up or bought while one is held.
    /// </summary>
    public class PotionSlot : PlayerAbility
    {
        [SerializeField] private PotionDefinition _startingPotion;
        [Tooltip("Resolves the synced potion id on clients (falls back to the starting potion).")]
        [SerializeField] private ItemDatabase _itemDatabase;

        private readonly NetworkVariable<FixedString64Bytes> _potionId = new();

        /// <summary>True if a potion is carried.</summary>
        public bool HasPotion => !_potionId.Value.IsEmpty;
        /// <summary>The carried potion (null if none).</summary>
        public PotionDefinition Potion => Resolve(_potionId.Value);
        /// <summary>Raised on every machine when the potion is gained or used. Arg: potion or null.</summary>
        public event Action<PotionDefinition> PotionChanged;
        /// <summary>Raised on every machine after drinking. Arg: HP restored.</summary>
        public event Action<float> Drank;

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            _potionId.OnValueChanged += OnChanged;
            if (IsServer && _startingPotion) _potionId.Value = new FixedString64Bytes(_startingPotion.Id);
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();
            _potionId.OnValueChanged -= OnChanged;
        }

        /// <inheritdoc/>
        protected override void Bind(IPlayerIntent intent) => intent.UsePotionPressed += OnUsePressed;
        /// <inheritdoc/>
        protected override void Unbind(IPlayerIntent intent) => intent.UsePotionPressed -= OnUsePressed;

        /// <summary>Server: add a potion. False if one is already carried.</summary>
        public bool ServerTryAdd(PotionDefinition potion)
        {
            if (!IsServer || !potion || !PotionRules.CanAdd(HasPotion ? 1 : 0)) return false;
            _potionId.Value = new FixedString64Bytes(potion.Id);
            return true;
        }

        private void OnUsePressed()
        {
            var h = Avatar.Health;
            if (Avatar.CanAct && PotionRules.CanDrink(HasPotion ? 1 : 0, h.Current, h.Max)) DrinkRpc();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void DrinkRpc() => ServerDrink();

        /// <summary>Server: drink the carried potion if it would heal. Returns true if drunk.</summary>
        public bool ServerDrink()
        {
            var h = Avatar.Health;
            var potion = Potion;
            if (!IsServer || !potion || !PotionRules.CanDrink(1, h.Current, h.Max)) return false;
            float amount = PotionRules.HealAmount(potion.HealFraction, h.Current, h.Max);
            h.Heal(amount);
            _potionId.Value = default;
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
    }
}
