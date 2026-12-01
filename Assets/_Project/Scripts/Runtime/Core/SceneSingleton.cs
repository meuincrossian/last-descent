using UnityEngine;

namespace LastDescent.Core
{
    /// <summary>
    /// Base for the few scene-wide managers (game flow, camera rig, pool registry).
    /// The instance lives as long as its scene; a duplicate destroys itself.
    /// Works for both MonoBehaviour and NetworkBehaviour managers via <see cref="SceneSingletonHelper"/>.
    /// </summary>
    public abstract class SceneSingleton<T> : MonoBehaviour where T : MonoBehaviour
    {
        /// <summary>The live instance, or null.</summary>
        public static T Instance { get; private set; }

        /// <summary>Registers the instance. Override and call base.Awake() if you need Awake.</summary>
        protected virtual void Awake()
        {
            if (Instance && Instance != this) { Destroy(gameObject); return; }
            Instance = this as T;
        }

        /// <summary>Clears the instance.</summary>
        protected virtual void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }

    /// <summary>Same pattern for NetworkBehaviour managers (C# has no multiple inheritance).</summary>
    public static class SceneSingletonHelper
    {
        /// <summary>Register <paramref name="self"/> into <paramref name="slot"/>. Returns false if it is a duplicate (and destroys it).</summary>
        public static bool Register<T>(ref T slot, T self) where T : MonoBehaviour
        {
            if (slot && slot != self) { Object.Destroy(self.gameObject); return false; }
            slot = self;
            return true;
        }

        /// <summary>Clear the slot if it holds <paramref name="self"/>.</summary>
        public static void Unregister<T>(ref T slot, T self) where T : MonoBehaviour
        {
            if (slot == self) slot = null;
        }
    }
}
