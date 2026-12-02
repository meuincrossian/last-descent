using PrimeTween;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastDescent.Core
{
    /// <summary>
    /// Stops every running tween when a scene unloads (leaving a room, restarting a run, test teardown).
    /// All tweens in this game are cosmetic and scene-bound; without this, tweens whose targets were just
    /// destroyed log PrimeTween "OnComplete callback was ignored" errors on the next frame.
    /// </summary>
    public static class TweenSceneGuard
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }

        private static void OnSceneUnloaded(Scene scene) => Tween.StopAll();
    }
}
