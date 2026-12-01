using LastDescent.Boss;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastDescent.EditorTools
{
    /// <summary>
    /// Places the Guardian and its four pylons in the OPEN scene (for the lead's integration). Idempotent: an existing
    /// <c>[Boss]</c> root is rebuilt. Does not save the scene, except <see cref="CreateTestScene"/>.
    /// </summary>
    public static class BossSceneWiring
    {
        private const string RootName = "[Boss]";
        private const string SpawnName = "BossSpawn_r6_6";
        private const string SourceScene = "Assets/Scenes/AncientDungeon.unity";
        private const string TestScene = "Assets/_Project/Scenes/Boss_Test.unity";
        private static readonly Vector2 FallbackCenter = new(186.5f, 33.5f);

        /// <summary>Half the side of the pylon square, in tiles.</summary>
        public const float PylonOffset = 8f;

        /// <summary>Wire the boss into the open scene.</summary>
        [MenuItem("LastDescent/Wire/Boss (open scene)")]
        public static void Wire()
        {
            var guardianPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossBuilder.GuardianPath);
            var pylonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossBuilder.PylonPath);
            if (!guardianPrefab || !pylonPrefab) { Debug.LogError("[LD] Run LastDescent/Build/Boss first."); return; }

            var spawn = GameObject.Find(SpawnName);
            Vector2 center = spawn ? (Vector2)spawn.transform.position : FallbackCenter;
            if (!spawn) Debug.LogWarning($"[LD] {SpawnName} not found, using {FallbackCenter}.");

            var old = GameObject.Find(RootName);
            if (old) Object.DestroyImmediate(old);
            var root = new GameObject(RootName);

            var guardianGo = (GameObject)PrefabUtility.InstantiatePrefab(guardianPrefab, root.scene);
            guardianGo.transform.SetParent(root.transform, false);
            guardianGo.transform.position = center;
            var guardian = guardianGo.GetComponent<Guardian>();

            Vector2[] corners = { new(-1, 1), new(1, 1), new(1, -1), new(-1, -1) }; // NW, NE, SE, SW
            var pylons = new ArmorPylon[corners.Length];
            for (int i = 0; i < corners.Length; i++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(pylonPrefab, root.scene);
                go.name = $"ArmorPylon_{i}";
                go.transform.SetParent(root.transform, false);
                go.transform.position = center + corners[i] * PylonOffset;
                pylons[i] = go.GetComponent<ArmorPylon>();
                var pso = new SerializedObject(pylons[i]);
                pso.FindProperty("_tetherTarget").objectReferenceValue = guardianGo.transform;
                pso.ApplyModifiedPropertiesWithoutUndo();
            }

            var so = new SerializedObject(guardian);
            var arr = so.FindProperty("_pylons");
            arr.arraySize = pylons.Length;
            for (int i = 0; i < pylons.Length; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = pylons[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log($"[LD] BossSceneWiring: Guardian at {center}, 4 pylons ±{PylonOffset}.");
        }

        /// <summary>Copy the map into <c>Boss_Test.unity</c>, wire the boss there and save it. Never touches the real map.</summary>
        [MenuItem("LastDescent/Wire/Boss Test Scene")]
        public static void CreateTestScene()
        {
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(TestScene))
            {
                if (!AssetDatabase.IsValidFolder("Assets/_Project/Scenes")) AssetDatabase.CreateFolder("Assets/_Project", "Scenes");
                AssetDatabase.CopyAsset(SourceScene, TestScene);
            }
            var scene = EditorSceneManager.OpenScene(TestScene, OpenSceneMode.Single);
            Wire();
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[LD] BossSceneWiring: Boss_Test.unity saved.");
        }

        /// <summary>Batch entry: build assets then the test scene.</summary>
        public static void BuildAndCreateTestScene()
        {
            BossBuilder.Build();
            CreateTestScene();
        }
    }
}
