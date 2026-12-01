using System;
using LastDescent.Core;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Traps
{
    /// <summary>
    /// T key: the Defender spends Scrap to send a supply drop to the Attacker — gold straight into the
    /// Attacker's wallet, plus energy announced through <see cref="SupplyDelivered"/> (and an optional pickup
    /// prefab dropped at the Attacker's feet). Works while the two are split up.
    /// </summary>
    [DisallowMultipleComponent]
    public class SupplySender : NetworkBehaviour
    {
        [SerializeField] private ScrapRules _rules;
        [Tooltip("Optional pickup spawned at the Attacker's feet (energy orb). NetworkObject prefabs are network-spawned.")]
        [SerializeField] private GameObject _supplyPickupPrefab;

        private IPlayerAvatar _avatar;
        private IntentBinding _intent;
        private float _readyAt;

        /// <summary>Every machine: a supply drop arrived. Args: attacker object, energy, gold.</summary>
        public static event Action<GameObject, int, int> SupplyDelivered;
        /// <summary>Owner: the server answered a supply request.</summary>
        public event Action<BuildResult> SendResult;

        /// <summary>Scrap rules used for the price and contents.</summary>
        public ScrapRules Rules => _rules;

        private void Awake()
        {
            _avatar = GetComponent<IPlayerAvatar>();
            _intent = new IntentBinding(gameObject, i => i.SendSupplyPressed += RequestSend, i => i.SendSupplyPressed -= RequestSend);
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn() => _intent.Release();

        private void Update()
        {
            if (IsSpawned && IsOwner) _intent.Refresh();
        }

        /// <summary>Owner: ask the server to send a supply drop.</summary>
        public void RequestSend()
        {
            if (!IsSpawned || !IsOwner) return;
            if (_avatar == null || _avatar.Role != PlayerRole.Defender) { SendResult?.Invoke(BuildResult.NotDefender); return; }
            SendRpc();
        }

        [Rpc(SendTo.Server)]
        private void SendRpc()
        {
            var result = ServerTrySend(out var attacker);
            ResultRpc(result);
            if (result != BuildResult.Ok) return;
            DeliveredRpc(attacker.gameObject.GetComponent<NetworkObject>(), _rules.SupplyEnergy, _rules.SupplyGold);
        }

        private BuildResult ServerTrySend(out IPlayerAvatar attacker)
        {
            attacker = null;
            if (_avatar == null || _avatar.Role != PlayerRole.Defender) return BuildResult.NotDefender;
            if (!_rules) return BuildResult.NoTrapSelected;
            if (Time.time < _readyAt) return BuildResult.OnCooldown;
            attacker = PlayerRegistry.WithRole(PlayerRole.Attacker);
            if (attacker == null || attacker.Wallet == null || attacker.Health == null || !attacker.Health.IsAlive) return BuildResult.NoAttacker;
            var wallet = _avatar.Wallet;
            if (!wallet || !wallet.TrySpend(Currency.Scrap, _rules.SupplyScrapCost)) return BuildResult.NotEnoughScrap;

            _readyAt = Time.time + _rules.SupplyCooldown;
            attacker.Wallet.Add(Currency.Gold, _rules.SupplyGold);
            if (_supplyPickupPrefab) SpawnPickup(attacker.gameObject.transform.position);
            return BuildResult.Ok;
        }

        private void SpawnPickup(Vector2 at)
        {
            var go = Instantiate(_supplyPickupPrefab, at, Quaternion.identity);
            if (go.TryGetComponent(out NetworkObject no)) no.Spawn(true);
        }

        [Rpc(SendTo.Owner)]
        private void ResultRpc(BuildResult result) => SendResult?.Invoke(result);

        [Rpc(SendTo.ClientsAndHost)]
        private void DeliveredRpc(NetworkObjectReference attacker, int energy, int gold)
        {
            if (!attacker.TryGet(out var no)) return;
            SupplyDelivered?.Invoke(no.gameObject, energy, gold);
            GameEvents.RaiseNotify($"Supply drop: +{gold} gold, +{energy} energy", 2f);
        }
    }
}
