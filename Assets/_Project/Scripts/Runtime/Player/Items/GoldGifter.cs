using System;
using LastDescent.Core;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>G: gives gold to the teammate (works while split up). Server moves it with <see cref="Wallet.TransferGold"/>.</summary>
    public class GoldGifter : PlayerAbility
    {
        [SerializeField, Min(1)] private int _amount = 20;

        /// <summary>Raised on every machine after a gift. Args: giver, receiver, amount.</summary>
        public static event Action<GameObject, GameObject, int> Gifted;

        /// <inheritdoc/>
        protected override void Bind(IPlayerIntent intent) => intent.GiftGoldPressed += OnGiftPressed;
        /// <inheritdoc/>
        protected override void Unbind(IPlayerIntent intent) => intent.GiftGoldPressed -= OnGiftPressed;

        private void OnGiftPressed()
        {
            if (Avatar.Wallet.Gold > 0) GiftRpc();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void GiftRpc() => ServerGift();

        /// <summary>Server: send the gift to the other player. Returns gold moved.</summary>
        public int ServerGift()
        {
            if (!IsServer) return 0;
            var mate = Teammate();
            if (mate == null) return 0;
            int moved = Avatar.Wallet.TransferGold(mate.Wallet, _amount);
            if (moved > 0) GiftedRpc(mate.gameObject.GetComponent<NetworkObject>(), moved);
            return moved;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void GiftedRpc(NetworkObjectReference receiver, int amount)
        {
            receiver.TryGet(out var mate);
            Gifted?.Invoke(gameObject, mate ? mate.gameObject : null, amount);
            if (Avatar.IsDriver && !Avatar.IsBot) GameEvents.RaiseNotify($"Sent {amount} gold");
        }

        private IPlayerAvatar Teammate()
        {
            foreach (var p in PlayerRegistry.All)
                if (!ReferenceEquals(p, Avatar) && p.Wallet) return p;
            return null;
        }
    }
}
