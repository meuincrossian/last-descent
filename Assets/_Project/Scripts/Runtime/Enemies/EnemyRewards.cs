using System.Collections.Generic;
using LastDescent.Core;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Enemies
{
    /// <summary>Server-side payouts when an enemy dies: gold to the killer, scrap to the Defender, loot drops.</summary>
    public static class EnemyRewards
    {
        /// <summary>
        /// Player avatar owned by <paramref name="clientId"/>. The host owns both its own avatar and the bot,
        /// so a human avatar wins over the bot when both match.
        /// </summary>
        public static IPlayerAvatar FindByClient(ulong clientId)
        {
            if (clientId == DamageInfo.NoOwner) return null;
            IPlayerAvatar bot = null;
            foreach (var p in PlayerRegistry.All)
            {
                if (p == null || p.OwnerClientId != clientId) continue;
                if (!p.IsBot) return p;
                bot ??= p;
            }
            return bot;
        }

        /// <summary>
        /// Gold to the killer (if a player): a coin pops out at <paramref name="position"/> and flies to the killer
        /// (prototype feel), or straight into the wallet when the definition has no coin prefab. For corridor kills
        /// the Defender also earns gold (it buys traps with it).
        /// </summary>
        public static IPlayerAvatar Grant(EnemyDefinition def, in DamageInfo killingHit, bool corridorKill, Vector2 position)
        {
            var killer = killingHit.SourceTeam == Team.Player ? FindByClient(killingHit.SourceClientId) : null;
            if (killer?.Wallet && def.GoldValue > 0)
            {
                if (def.GoldPickup) DropGold(def.GoldPickup, def.GoldValue, position, killer);
                else killer.Wallet.Add(Currency.Gold, def.GoldValue);
            }
            if (corridorKill && def.ScrapValue > 0)
            {
                var defender = PlayerRegistry.WithRole(PlayerRole.Defender);
                if (defender?.Wallet) defender.Wallet.Add(Currency.Gold, def.ScrapValue); // Defender builds with gold
            }
            return killer;
        }

        private static void DropGold(GameObject prefab, int amount, Vector2 position, IPlayerAvatar recipient)
        {
            var go = Object.Instantiate(prefab, position, Quaternion.identity);
            var coin = go.GetComponent<LastDescent.Player.CurrencyPickup>();
            if (!coin) { Object.Destroy(go); recipient.Wallet.Add(Currency.Gold, amount); return; }
            coin.ServerSetAmount(amount);
            go.GetComponent<NetworkObject>().Spawn(true);
            coin.ServerSetRecipient(recipient);
            coin.ServerToss(Random.insideUnitCircle.normalized * 2f);
        }

        /// <summary>Spawn rolled drops around <paramref name="position"/>. Networked prefabs are spawned through NGO.</summary>
        public static void SpawnLoot(List<LootDrop> drops, Vector2 position, System.Random rng)
        {
            foreach (var drop in drops)
            {
                for (int i = 0; i < drop.Count; i++)
                {
                    var offset = new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 0.8f;
                    var go = Object.Instantiate(drop.Prefab, position + offset, Quaternion.identity);
                    if (go.TryGetComponent(out NetworkObject no) && NetworkManager.Singleton && NetworkManager.Singleton.IsServer)
                        no.Spawn(true);
                }
            }
        }
    }
}
