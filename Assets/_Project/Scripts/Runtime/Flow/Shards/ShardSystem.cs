using System;
using System.Collections;
using System.Collections.Generic;
using LastDescent.Core;
using LastDescent.FX;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Flow
{
    /// <summary>
    /// Team inventory of the four seal shards (synced bitmask) and the reveal → glow → auto-collect beat.
    /// The server picks the collector by <see cref="ShardRules"/>; every machine plays the pickup visual,
    /// and <see cref="GameEvents.ShardCollected"/> fires on every machine when the bit lands.
    /// </summary>
    public class ShardSystem : NetworkBehaviour
    {
        [SerializeField] private ShardDefinition[] _shards = new ShardDefinition[ShardInventory.ShardCount];
        [SerializeField] private ShardPickupVisual _pickupPrefab;
        [SerializeField] private FlowTuning _tuning;

        private readonly NetworkVariable<byte> _mask = new();
        private byte _pendingMask;

        /// <summary>Current team inventory.</summary>
        public ShardInventory Inventory => new(IsSpawned ? _mask.Value : (byte)0);
        /// <summary>Shard data by index.</summary>
        public ShardDefinition Definition(int index) => index >= 0 && index < _shards.Length ? _shards[index] : null;
        /// <summary>All shard definitions.</summary>
        public IReadOnlyList<ShardDefinition> Definitions => _shards;
        /// <summary>Server: shard landed in the inventory. Arg: index.</summary>
        public event Action<int> ServerCollected;
        /// <summary>Every machine: inventory changed. Arg: new inventory.</summary>
        public event Action<ShardInventory> InventoryChanged;

        /// <inheritdoc/>
        public override void OnNetworkSpawn() => _mask.OnValueChanged += OnMaskChanged;

        /// <inheritdoc/>
        public override void OnNetworkDespawn() => _mask.OnValueChanged -= OnMaskChanged;

        /// <summary>
        /// Server: shard <paramref name="index"/> appears at <paramref name="position"/>, glows, then flies to the
        /// right player and is added to the team inventory. Ignored if already held or on its way.
        /// </summary>
        public void ServerReveal(int index, Vector2 position)
        {
            if (!IsServer || index < 0 || index >= ShardInventory.ShardCount) return;
            byte bit = (byte)(1 << index);
            if ((_mask.Value & bit) != 0 || (_pendingMask & bit) != 0) return;
            _pendingMask |= bit;

            var collector = ChooseCollector(index, position);
            var reference = collector != null && collector.gameObject.TryGetComponent<NetworkObject>(out var no)
                ? new NetworkObjectReference(no) : default;
            RevealRpc(index, position, collector != null, reference);
            StartCoroutine(CollectAfterGlow(index, bit));
        }

        private IEnumerator CollectAfterGlow(int index, byte bit)
        {
            float glow = _tuning ? _tuning.ShardGlowSeconds : 1f;
            yield return new WaitForSeconds(glow + ShardPickupVisual.FlySeconds);
            _pendingMask &= (byte)~bit;
            _mask.Value |= bit;
            ServerCollected?.Invoke(index);
        }

        private static IPlayerAvatar ChooseCollector(int index, Vector2 position)
        {
            var players = PlayerRegistry.All;
            var roles = new List<PlayerRole>(players.Count);
            var alive = new List<bool>(players.Count);
            var distances = new List<float>(players.Count);
            foreach (var p in players)
            {
                roles.Add(p.Role);
                alive.Add(p.Health && p.Health.IsAlive);
                distances.Add(Vector2.Distance(p.gameObject.transform.position, position));
            }
            int pick = ShardRules.ChooseCollector(index, roles, alive, distances);
            return pick >= 0 ? players[pick] : null;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void RevealRpc(int index, Vector2 position, bool hasCollector, NetworkObjectReference collector)
        {
            var def = Definition(index);
            if (!_pickupPrefab || !def) return;
            Transform target = hasCollector && collector.TryGet(out var no) ? no.transform : null;
            FXEvents.PixelFx(PixelFxId.CollectBurst, position, default, 1.2f);
            var visual = Instantiate(_pickupPrefab, position, Quaternion.identity);
            visual.Play(def, target, _tuning ? _tuning.ShardGlowSeconds : 1f);
        }

        private void OnMaskChanged(byte previous, byte value)
        {
            var before = new ShardInventory(previous);
            var now = new ShardInventory(value);
            foreach (int i in ShardInventory.Added(before, now))
            {
                GameEvents.RaiseShardCollected(i, now.Count);
                var def = Definition(i);
                GameEvents.RaiseNotify($"{(def ? def.DisplayName : $"Shard {i + 1}")} ({now.Count}/{ShardInventory.ShardCount})", 2.5f);
            }
            InventoryChanged?.Invoke(now);
        }
    }
}
