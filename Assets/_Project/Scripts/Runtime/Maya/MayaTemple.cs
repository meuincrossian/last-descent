using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastDescent.Maya
{
    /// <summary>
    /// The MAYA TEMPLE chapter map: the co-op puzzle scene "PuzzleDungeon" (index 1 in the co-op lobby's map cards and in
    /// the chapter progress). The host loads it for both machines through NGO's scene manager; see <see cref="MayaTempleNet"/>.
    /// </summary>
    public static class MayaTemple
    {
        /// <summary>Scene name (Assets/Scenes/PuzzleDungeon.unity, in the build scene list).</summary>
        public const string SceneName = "PuzzleDungeon";
        /// <summary>Index of MAYA TEMPLE in the lobby map cards and in the chapter 1 progress nodes.</summary>
        public const int MapIndex = 1;

        /// <summary>True while the Maya Temple is the active scene.</summary>
        public static bool IsActive => SceneManager.GetActiveScene().name == SceneName;

        /// <summary>
        /// Server: load the Maya Temple for everyone (single mode: the game scene and its players unload).
        /// Returns false, and logs why, if the load could not start.
        /// </summary>
        public static bool ServerLoad(NetworkManager nm)
        {
            if (!nm || !nm.IsServer) return false;
            if (!nm.NetworkConfig.EnableSceneManagement || nm.SceneManager == null)
            {
                Debug.LogError("[Maya] Loading the Maya Temple needs NGO scene management enabled.");
                return false;
            }
            var status = nm.SceneManager.LoadScene(SceneName, LoadSceneMode.Single);
            if (status == SceneEventProgressStatus.Started) return true;
            Debug.LogError($"[Maya] Could not load '{SceneName}': {status}. Is it in the build scene list?");
            return false;
        }
    }
}
