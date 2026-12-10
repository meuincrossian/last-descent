using System;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Core
{
    /// <summary>Currencies a player owns.</summary>
    public enum Currency : byte { Gold = 0, Scrap = 1 }

    /// <summary>
    /// Per-player money. Gold buys items at the trader; Scrap (Defender) builds and upgrades traps.
    /// Server-authoritative; clients read the values and listen to <see cref="Changed"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public class Wallet : NetworkBehaviour
    {
        [SerializeField, Min(0)] private int _startGold;
        [SerializeField, Min(0)] private int _startScrap;

        private readonly NetworkVariable<int> _gold = new();
        private readonly NetworkVariable<int> _scrap = new();

        /// <summary>Raised on every machine. Args: currency, new amount, delta.</summary>
        public event Action<Currency, int, int> Changed;

        /// <summary>Current gold.</summary>
        public int Gold => _gold.Value;
        /// <summary>Current scrap.</summary>
        public int Scrap => _scrap.Value;

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            if (IsServer) { _gold.Value = _startGold; _scrap.Value = _startScrap; }
            _gold.OnValueChanged += OnGold;
            _scrap.OnValueChanged += OnScrap;
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            _gold.OnValueChanged -= OnGold;
            _scrap.OnValueChanged -= OnScrap;
        }

        /// <summary>Amount of <paramref name="currency"/>.</summary>
        public int Get(Currency currency) => currency == Currency.Gold ? _gold.Value : _scrap.Value;

        /// <summary>True if the wallet holds at least <paramref name="amount"/>.</summary>
        public bool CanAfford(Currency currency, int amount) => Get(currency) >= amount;

        /// <summary>Server: add (or remove with a negative amount, clamped at 0).</summary>
        public void Add(Currency currency, int amount)
        {
            if (!IsServer || amount == 0) return;
            var v = currency == Currency.Gold ? _gold : _scrap;
            v.Value = Mathf.Max(0, v.Value + amount);
        }

        /// <summary>Server: spend if affordable. Returns false and changes nothing otherwise.</summary>
        public bool TrySpend(Currency currency, int amount)
        {
            if (!IsServer || amount < 0 || !CanAfford(currency, amount)) return false;
            Add(currency, -amount);
            return true;
        }

        /// <summary>Server: move gold to another wallet (the G key gift). Returns the amount moved.</summary>
        public int TransferGold(Wallet to, int amount)
        {
            if (!IsServer || !to || to == this) return 0;
            int moved = Mathf.Min(amount, _gold.Value);
            if (moved <= 0) return 0;
            Add(Currency.Gold, -moved);
            to.Add(Currency.Gold, moved);
            return moved;
        }

        private void OnGold(int previous, int value) => Changed?.Invoke(Currency.Gold, value, value - previous);
        private void OnScrap(int previous, int value) => Changed?.Invoke(Currency.Scrap, value, value - previous);
    }
}
