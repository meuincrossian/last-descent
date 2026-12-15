using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastDescent.Net
{
    /// <summary>
    /// Restarts the run by reloading the game scene through NGO's scene manager, so host and client reload together.
    /// Player objects are spawned with destroyWithScene, so the reload clears them and PlayerSpawner spawns fresh ones.
    /// </summary>
    public class NetworkSceneFlow : MonoBehaviour
    {
        [Tooltip("Scene to load on restart. Empty = reload the active scene. It must be in the Build Profile scene list.")]
        [SerializeField] private string _gameSceneName = "";

        private static NetworkSceneFlow _instance;

        /// <summary>Raised on the server just before the game scene reloads.</summary>
        public static event Action RestartStarted;

        private void Awake()
        {
            if (_instance && _instance != this) { Destroy(this); return; }
            _instance = this;
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        /// <summary>
        /// Restart the run. On the server (host) this reloads the game scene for everyone. On a pure client it does
        /// nothing (only the host restarts). With no network running it reloads the scene locally.
        /// </summary>
        public static void RequestRestart()
        {
            var nm = NetworkManager.Singleton;
            if (!nm || !nm.IsListening) { ReloadLocally(); return; }
            if (!nm.IsServer)
            {
                Debug.LogWarning("[LD] Only the host can restart the run.");
                return;
            }
            if (!nm.NetworkConfig.EnableSceneManagement || nm.SceneManager == null)
            {
                Debug.LogError("[LD] Restart needs NGO scene management enabled.");
                return;
            }

            string scene = _instance && !string.IsNullOrEmpty(_instance._gameSceneName)
                ? _instance._gameSceneName
                : SceneManager.GetActiveScene().name;
            RestartStarted?.Invoke();
            var status = nm.SceneManager.LoadScene(scene, LoadSceneMode.Single);
            if (status != SceneEventProgressStatus.Started)
                Debug.LogError($"[LD] Restart failed to load '{scene}': {status}. Is it in the build scene list?");
        }

        /// <summary>Reload the active scene without the network (after leaving a session); from the Maya Temple, load the game scene.</summary>
        public static void ReloadLocally()
        {
            var active = SceneManager.GetActiveScene();
            // Leaving the Maya Temple map goes back to the game scene (first in the build list): menu, lobby and run live there.
            if (active.name == Maya.MayaTemple.SceneName) { SceneManager.LoadScene(0); return; }
            if (active.buildIndex >= 0) { SceneManager.LoadScene(active.buildIndex); return; }
#if UNITY_EDITOR
            // Scene opened in the editor but not in the build list.
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(active.path,
                new LoadSceneParameters(LoadSceneMode.Single));
#else
            Debug.LogError($"[LD] Cannot reload '{active.name}': it is not in the build scene list.");
#endif
        }
    }
}
