using System;
using LastDescent.Core;
using UnityEngine;

namespace LastDescent.Traps
{
    /// <summary>
    /// Keeps a subscription to the active <see cref="IPlayerIntent"/> on a player object. A player may carry
    /// several intents (human reader, bot brain); the enabled one wins, and the binding follows it if that changes.
    /// </summary>
    public sealed class IntentBinding
    {
        private readonly GameObject _owner;
        private readonly Action<IPlayerIntent> _subscribe;
        private readonly Action<IPlayerIntent> _unsubscribe;
        private IPlayerIntent _current;

        /// <summary>The bound intent, or null.</summary>
        public IPlayerIntent Current => _current;

        /// <summary>Create a binding for <paramref name="owner"/>. The callbacks add/remove event handlers.</summary>
        public IntentBinding(GameObject owner, Action<IPlayerIntent> subscribe, Action<IPlayerIntent> unsubscribe)
        {
            _owner = owner;
            _subscribe = subscribe;
            _unsubscribe = unsubscribe;
        }

        /// <summary>Re-pick the enabled intent if it changed. Cheap enough to call every frame.</summary>
        public void Refresh()
        {
            var best = Pick(_owner);
            if (ReferenceEquals(best, _current)) return;
            Release();
            _current = best;
            if (_current != null) _subscribe(_current);
        }

        /// <summary>Drop the subscription.</summary>
        public void Release()
        {
            if (_current != null) _unsubscribe(_current);
            _current = null;
        }

        /// <summary>The enabled intent on <paramref name="go"/> (or the first one if none is enabled).</summary>
        public static IPlayerIntent Pick(GameObject go)
        {
            if (!go) return null;
            var all = go.GetComponents<IPlayerIntent>();
            foreach (var i in all)
                if (i is Behaviour b && b.isActiveAndEnabled) return i;
            return all.Length > 0 && !(all[0] is Behaviour) ? all[0] : null;
        }
    }
}
