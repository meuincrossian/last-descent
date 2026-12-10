using LastDescent.Core;
using LastDescent.Player;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Flow
{
    /// <summary>
    /// The merchant of room 5. Shows the art pack's Merchant prefab as a local visual and, on the server,
    /// rolls this run's stock from a <see cref="ShopPool"/> onto its <see cref="ShopPedestal"/>s.
    /// Both roles may buy attack items and weapon upgrades here; the Defender also buys support items (traps, armor).
    /// Pedestal prices are discounted by the pool's <see cref="ShopPool.PriceMultiplier"/>; upgrade costs are not.
    /// </summary>
    public class Trader : NetworkBehaviour, IInteractable
    {
        [SerializeField] private ShopPool _pool;
        [SerializeField] private ShopPedestal[] _pedestals = new ShopPedestal[0];
        [Tooltip("Art pack Merchant prefab (Assets/LastDescentCharacterPack/Prefabs/Merchant.prefab).")]
        [SerializeField] private GameObject _merchantVisual;
        [Tooltip("Gold for each weapon upgrade, in order (3 entries = 3 upgrades max). Pressing E on the Trader upgrades the weapon in hand.")]
        [SerializeField] private int[] _weaponUpgradeCosts = { 30, 50, 80 };
        [Tooltip("Fixed seed for testing; -1 = random each run.")]
        [SerializeField] private int _seed = -1;

        private bool _stocked;

        /// <inheritdoc/>
        public string Prompt
        {
            get
            {
                var weapons = LocalWeapons();
                var w = weapons ? weapons.ActiveWeapon : null;
                if (w == null) return "Talk";
                int cost = NextCost(weapons);
                return cost < 0
                    ? $"{w.Definition.DisplayName} is fully upgraded"
                    : $"Upgrade {w.Definition.DisplayName} to +{weapons.UpgradeLevel(weapons.ActiveSlot) + 1} ({cost} gold, +{Mathf.RoundToInt(weapons.UpgradeDamagePerLevel * 100f)}% dmg)";
            }
        }

        // Gold for the active weapon's next upgrade, or -1 at max level.
        private int NextCost(WeaponHolder weapons)
        {
            int level = weapons.UpgradeLevel(weapons.ActiveSlot);
            return level < _weaponUpgradeCosts.Length ? _weaponUpgradeCosts[level] : -1;
        }

        // The weapons of the human player on this machine (for the prompt).
        private static WeaponHolder LocalWeapons()
        {
            var nm = NetworkManager.Singleton;
            if (!nm) return null;
            foreach (var p in PlayerRegistry.All)
                if (p != null && !p.IsBot && p.OwnerClientId == nm.LocalClientId)
                    return p.gameObject.GetComponent<WeaponHolder>();
            return null;
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            if (_merchantVisual && transform.childCount == 0)
                Instantiate(_merchantVisual, transform.position, Quaternion.identity, transform);
            if (IsServer) ServerRestock();
        }

        /// <summary>Server: roll stock once per run (idempotent).</summary>
        public void ServerRestock()
        {
            if (!IsServer || _stocked || !_pool) return;
            _stocked = true;
            int seed = _seed >= 0 ? _seed : Random.Range(0, int.MaxValue);
            var stock = _pool.Roll(_pedestals.Length, seed);
            for (int i = 0; i < _pedestals.Length; i++)
                if (_pedestals[i]) _pedestals[i].ServerSetStock(i < stock.Count ? stock[i] : null);
        }

        /// <inheritdoc/>
        public bool CanInteract(GameObject interactor) => Interactors.Avatar(interactor) != null;

        /// <inheritdoc/>
        public void Interact(GameObject interactor)
        {
            var avatar = Interactors.Avatar(interactor);
            if (!IsServer || avatar == null) return;
            var target = RpcTarget.Single(avatar.OwnerClientId, RpcTargetUse.Temp);
            var weapons = avatar.gameObject.GetComponent<WeaponHolder>();
            var w = weapons ? weapons.ActiveWeapon : null;
            if (w == null) { TellRpc("\"Spend your gold wisely, raiders. The Guardian waits beyond.\"", target); return; }

            int cost = NextCost(weapons);
            if (cost < 0) { TellRpc($"\"Your {w.Definition.DisplayName} can't get any better.\"", target); return; }
            if (!avatar.Wallet || !avatar.Wallet.TrySpend(Currency.Gold, cost)) { TellRpc($"Need {cost} gold to upgrade.", target); return; }
            weapons.ServerUpgradeActive();
            TellRpc($"{w.Definition.DisplayName} upgraded to +{weapons.UpgradeLevel(weapons.ActiveSlot)}.", target);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void TellRpc(string text, RpcParams rpcParams = default) => GameEvents.RaiseNotify(text, 3f);

        /// <summary>Builder use.</summary>
        public void EditorSet(ShopPedestal[] pedestals) => _pedestals = pedestals;
    }
}
