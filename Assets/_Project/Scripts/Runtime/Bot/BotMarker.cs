using System;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Bot
{
    /// <summary>
    /// Networked "this player is the AI teammate" flag. Lives on the player prefab (or the PlayerBot variant).
    /// The server sets it before spawning; every machine can read <see cref="IsBot"/>.
    /// The Player feature's <c>IPlayerAvatar.IsBot</c> should return <see cref="IsBot"/>, and the avatar should
    /// read its intent from <see cref="BotIntent"/> instead of <c>PlayerInputReader</c> when it is true.
    /// </summary>
    [DisallowMultipleComponent]
    public class BotMarker : NetworkBehaviour
    {
        private readonly NetworkVariable<bool> _isBot = new();

        /// <summary>True for the AI teammate (valid on every machine once spawned).</summary>
        public bool IsBot => _isBot.Value;

        /// <summary>Raised on every machine when the flag changes (including the initial sync).</summary>
        public event Action<bool> Changed;

        /// <summary>Server: mark the object. Call before or right after Spawn.</summary>
        public void ServerSetBot(bool isBot)
        {
            if (NetworkManager && !NetworkManager.IsServer) return;
            _isBot.Value = isBot;
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            _isBot.OnValueChanged += OnChanged;
            if (_isBot.Value) Changed?.Invoke(true);
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn() => _isBot.OnValueChanged -= OnChanged;

        private void OnChanged(bool previous, bool value) => Changed?.Invoke(value);

        /// <summary>True if <paramref name="go"/> carries a marker flagged as bot.</summary>
        public static bool IsBotObject(GameObject go) => go && go.TryGetComponent(out BotMarker m) && m.IsBot;
    }
}
