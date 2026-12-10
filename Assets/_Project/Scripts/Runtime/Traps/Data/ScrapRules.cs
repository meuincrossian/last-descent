using UnityEngine;

namespace LastDescent.Traps
{
    /// <summary>Tunable Scrap economy for the Defender: starting scrap, upgrade cost curve, supply drop.</summary>
    [CreateAssetMenu(menuName = "LastDescent/Traps/Scrap Rules", fileName = "ScrapRules")]
    public class ScrapRules : ScriptableObject
    {
        [Header("Economy")]
        [Tooltip("Scrap granted once when a player becomes the Defender.")]
        [SerializeField, Min(0)] private int _startingScrap = 60;
        [Tooltip("Suggested scrap per enemy killed in a corridor (read by whoever pays the bounty).")]
        [SerializeField, Min(0)] private int _scrapPerCorridorKill = 3;
        [Tooltip("Upgrade L→L+1 costs buildCost × (base + step × (L−1)).")]
        [SerializeField, Min(0f)] private float _upgradeBaseFactor = 0.75f;
        [SerializeField, Min(0f)] private float _upgradeStepFactor = 0.25f;

        [Header("Mana (energy) cost of traps")]
        [Tooltip("Energy the Defender spends to place a trap (on top of the gold price).")]
        [SerializeField, Min(0)] private int _placeEnergyCost = 20;
        [Tooltip("Energy the Defender spends per trap upgrade (on top of the gold cost).")]
        [SerializeField, Min(0)] private int _upgradeEnergyCost = 15;

        [Header("Supply drop (T)")]
        [SerializeField, Min(0)] private int _supplyScrapCost = 15;
        [SerializeField, Min(0)] private int _supplyGold = 5;
        [SerializeField, Min(0)] private int _supplyEnergy = 25;
        [SerializeField, Min(0f)] private float _supplyCooldown = 8f;

        /// <summary>Scrap granted when the Defender role is assigned.</summary>
        public int StartingScrap => _startingScrap;
        /// <summary>Suggested corridor kill bounty.</summary>
        public int ScrapPerCorridorKill => _scrapPerCorridorKill;
        /// <summary>Energy spent to place a trap.</summary>
        public int PlaceEnergyCost => _placeEnergyCost;
        /// <summary>Energy spent per trap upgrade.</summary>
        public int UpgradeEnergyCost => _upgradeEnergyCost;
        /// <summary>Scrap cost of a supply drop.</summary>
        public int SupplyScrapCost => _supplyScrapCost;
        /// <summary>Gold the Attacker receives from a supply drop.</summary>
        public int SupplyGold => _supplyGold;
        /// <summary>Energy the Attacker receives from a supply drop (applied by whoever listens).</summary>
        public int SupplyEnergy => _supplyEnergy;
        /// <summary>Seconds between supply drops.</summary>
        public float SupplyCooldown => _supplyCooldown;

        /// <summary>Scrap to upgrade a trap of <paramref name="buildCost"/> from <paramref name="currentLevel"/>.</summary>
        public int UpgradeCost(int buildCost, int currentLevel) =>
            ScrapMath.UpgradeCost(buildCost, currentLevel, _upgradeBaseFactor, _upgradeStepFactor);
    }
}
