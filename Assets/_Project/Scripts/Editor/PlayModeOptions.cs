using LastDescent.DebugTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastDescent.EditorTools
{
    /// <summary>
    /// Editor play options: Play always starts in the Game scene (whatever scene is open), Solo with Bot can start
    /// by itself, and the demo autoplay can drive the local player. Menu: LastDescent → Play.
    /// </summary>
    [InitializeOnLoad]
    public static class PlayModeOptions
    {
        private const string GameScene = "Assets/_Project/Scenes/Game.unity";
        private const string AutoStartMenu = "LastDescent/Play/Auto-start Solo with Bot";
        private const string DemoMenu = "LastDescent/Play/Demo autoplay on start (F2 in game)";

        static PlayModeOptions()
        {
            EditorApplication.delayCall += ApplyStartScene;
            EditorApplication.delayCall += FrameIfLost;
            EditorSceneManager.sceneOpened += (_, _) => EditorApplication.delayCall += FrameIfLost;
        }

        /// <summary>Point the Scene view at the lobby (the map lives around x 20..190, y 33).</summary>
        [MenuItem("LastDescent/Play/Show the map in the Scene view")]
        public static void FrameMap()
        {
            var view = SceneView.lastActiveSceneView;
            if (!view) return;
            view.in2DMode = true;
            view.LookAt(new Vector3(23.5f, 33.5f, 0f), Quaternion.identity, 14f, true, true);
        }

        // Only when the Game scene is open and the Scene view looks at empty space near the origin.
        private static void FrameIfLost()
        {
            var view = SceneView.lastActiveSceneView;
            if (!view || EditorSceneManager.GetActiveScene().path != GameScene) return;
            if (view.pivot.x < 10f || view.pivot.y < 10f) FrameMap();
        }

        /// <summary>Make the Play button load the Game scene.</summary>
        private static void ApplyStartScene() =>
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(GameScene);

        [MenuItem(AutoStartMenu)]
        private static void ToggleAutoStart() => Flip(DebugBoot.AutoStartKey, true);
        [MenuItem(AutoStartMenu, true)]
        private static bool ToggleAutoStartCheck() => Check(AutoStartMenu, DebugBoot.AutoStartKey, true);

        [MenuItem(DemoMenu)]
        private static void ToggleDemo() => Flip(DebugBoot.DemoKey, false);
        [MenuItem(DemoMenu, true)]
        private static bool ToggleDemoCheck() => Check(DemoMenu, DebugBoot.DemoKey, false);

        private static void Flip(string key, bool fallback) => EditorPrefs.SetBool(key, !EditorPrefs.GetBool(key, fallback));

        private static bool Check(string menu, string key, bool fallback)
        {
            Menu.SetChecked(menu, EditorPrefs.GetBool(key, fallback));
            return true;
        }
    }
}
