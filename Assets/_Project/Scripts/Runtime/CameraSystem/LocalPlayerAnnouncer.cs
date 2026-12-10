using LastDescent.Core;
using UnityEngine;

namespace LastDescent.CameraSystem
{
    /// <summary>
    /// Test helper for offline scenes without the Player/Net features: raises
    /// <see cref="GameEvents.LocalPlayerSpawned"/> for this object on Start.
    /// Do not use in the real game scene (the Player feature raises the event there).
    /// </summary>
    public class LocalPlayerAnnouncer : MonoBehaviour
    {
        private void Start() => GameEvents.RaiseLocalPlayerSpawned(gameObject);
    }
}
