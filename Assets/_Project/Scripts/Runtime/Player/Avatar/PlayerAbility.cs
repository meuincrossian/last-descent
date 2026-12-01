using LastDescent.Core;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>
    /// Base for player components that react to the driver's <see cref="IPlayerIntent"/>
    /// (dodge, fire, potion, interact…). Handles (un)subscribing whenever the intent source changes,
    /// so subclasses only implement <see cref="Bind"/> / <see cref="Unbind"/>.
    /// </summary>
    [RequireComponent(typeof(PlayerAvatar))]
    public abstract class PlayerAbility : NetworkBehaviour
    {
        private IPlayerIntent _bound;

        /// <summary>The avatar on the same object.</summary>
        protected PlayerAvatar Avatar { get; private set; }
        /// <summary>Current intent on the driver machine, null elsewhere.</summary>
        protected IPlayerIntent Intent => _bound;

        /// <summary>Cache components here; call base.</summary>
        protected virtual void Awake() => Avatar = GetComponent<PlayerAvatar>();

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            Avatar.IntentChanged += OnIntentChanged;
            if (Avatar.IsDriver) OnIntentChanged(null, Avatar.Intent);
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            Avatar.IntentChanged -= OnIntentChanged;
            OnIntentChanged(_bound, null);
        }

        private void OnIntentChanged(IPlayerIntent old, IPlayerIntent current)
        {
            if (_bound != null) Unbind(_bound);
            _bound = current;
            if (_bound != null) Bind(_bound);
        }

        /// <summary>Subscribe to intent events.</summary>
        protected virtual void Bind(IPlayerIntent intent) { }
        /// <summary>Unsubscribe from intent events.</summary>
        protected virtual void Unbind(IPlayerIntent intent) { }
    }
}
