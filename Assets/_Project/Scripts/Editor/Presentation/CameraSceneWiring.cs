using System.Collections.Generic;
using System.Linq;
using AncientDungeon;
using LastDescent.CameraSystem;
using LastDescent.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastDescent.EditorTools
{
    /// <summary>
    /// Scene tools for the camera. <see cref="Wire"/> generates one <see cref="ConfinerZone"/>
    /// (trigger PolygonCollider2D on layer RoomTrigger) per <see cref="RoomController"/> (from its
    /// BoxCollider2D) and per corridor (between its two gates) in the OPEN scene.
    /// <see cref="BuildTestScene"/> makes <c>Assets/_Project/Scenes/Presentation_Test.unity</c>
    /// from a copy of the map — the real map scene is never modified.
    /// </summary>
    public static class CameraSceneWiring
    {
        /// <summary>Test scene path.</summary>
        public const string TestScenePath = "Assets/_Project/Scenes/Presentation_Test.unity";
        private const string MapScenePath = "Assets/Scenes/AncientDungeon.unity";
        private const string RootName = "CameraConfiners";
        private const float CorridorOverlap = 2f;   // corridor zones reach this far into the rooms
        private const float CorridorPadding = 1f;   // extra height above/below the gates

        /// <summary>(Re)generate confiner zones for every room and corridor in the open scene.</summary>
        [MenuItem("LastDescent/Presentation/Wire Camera Confiners (open scene)")]
        public static void Wire()
        {
            var scene = SceneManager.GetActiveScene();
            var old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RootName);
            if (old) Object.DestroyImmediate(old);
            var root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);

            int rooms = 0, corridors = 0;
            var roots = scene.GetRootGameObjects();
            var roomList = roots.SelectMany(r => r.GetComponentsInChildren<RoomController>(true)).ToList();
            var doors = roots.SelectMany(r => r.GetComponentsInChildren<DoorController>(true)).ToArray();
            if (roomList.Count == 0)
                Debug.LogWarning($"[LD] CameraSceneWiring: no RoomController in '{scene.path}'. If the art-pack components show as " +
                                 "missing scripts, run EnsureArtScriptsResolved() (stale Library cache) and reopen the scene.");
            foreach (var room in roomList)
            {
                var box = room.GetComponent<BoxCollider2D>();
                if (!box) continue;
                var rect = WorldRect(box);
                CreateZone(root.transform, $"Room{room.roomId}", rect);
                rooms++;
            }

            foreach (var group in doors.GroupBy(d => d.corridorId).OrderBy(g => g.Key))
            {
                var gates = group.ToList();
                if (gates.Count < 2) { Debug.LogWarning($"[LD] Corridor {group.Key} has {gates.Count} gate(s); skipped."); continue; }
                var rect = CorridorRect(gates);
                CreateZone(root.transform, $"Corridor{group.Key}", rect);
                corridors++;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[LD] CameraSceneWiring: {rooms} room zones, {corridors} corridor zones.");
        }

        /// <summary>Copy the map into the Presentation test scene and set it up with the presentation prefabs.</summary>
        [MenuItem("LastDescent/Presentation/Build Presentation Test Scene")]
        public static void BuildTestScene()
        {
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(PresentationBuilder.CameraRigPath)) PresentationBuilder.Build();

            EnsureArtScriptsResolved();

            AssetDatabase.DeleteAsset(TestScenePath);
            if (!AssetDatabase.CopyAsset(MapScenePath, TestScenePath)) { Debug.LogError("[LD] Could not copy the map scene."); return; }
            var scene = EditorSceneManager.OpenScene(TestScenePath, OpenSceneMode.Single);

            // Replace the map's old follow camera (only in this copy).
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (cam.CompareTag("MainCamera")) Object.DestroyImmediate(cam.gameObject);

            foreach (var path in new[] { PresentationBuilder.CameraRigPath, PresentationBuilder.PresentationFxPath, PresentationBuilder.AudioServicePath })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab) PrefabUtility.InstantiatePrefab(prefab, scene);
            }
            if (!Object.FindAnyObjectByType<GameTime>()) new GameObject("GameTime").AddComponent<GameTime>();

            // Offline stand-in for the Player feature: announce the map's test player as the local player.
            var player = Object.FindObjectsByType<Rigidbody2D>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .FirstOrDefault(b => b.CompareTag("Player"));
            if (player && !player.GetComponent<LocalPlayerAnnouncer>()) player.gameObject.AddComponent<LocalPlayerAnnouncer>();

            Wire();
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[LD] Presentation test scene saved: {TestScenePath}");
        }

        /// <summary>
        /// Works around a stale Library cache (e.g. a Library copied from another checkout) in which the
        /// art-pack MonoScripts no longer map to their classes, so RoomController/DoorController load as
        /// missing scripts. Force-reimports <c>Assets/Scripts</c> scripts if needed (touches Library only).
        /// </summary>
        public static void EnsureArtScriptsResolved()
        {
            var ms = AssetDatabase.LoadAssetAtPath<MonoScript>("Assets/Scripts/AncientDungeon/RoomController.cs");
            if (!ms || ms.GetClass() != null) return;
            foreach (var guid in AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets/Scripts" }))
                AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
            Debug.Log("[LD] Re-imported art-pack scripts (stale MonoScript cache).");
        }

        private static Rect WorldRect(BoxCollider2D box)
        {
            var t = box.transform;
            Vector2 center = t.TransformPoint(box.offset);
            Vector2 size = Vector2.Scale(box.size, new Vector2(Mathf.Abs(t.lossyScale.x), Mathf.Abs(t.lossyScale.y)));
            return new Rect(center - size * 0.5f, size);
        }

        private static Rect CorridorRect(List<DoorController> gates)
        {
            float xMin = float.MaxValue, xMax = float.MinValue, yMin = float.MaxValue, yMax = float.MinValue;
            foreach (var gate in gates)
            {
                var box = gate.GetComponent<BoxCollider2D>() ? gate.GetComponent<BoxCollider2D>() : gate.blocker;
                Rect r = box ? WorldRect(box) : new Rect((Vector2)gate.transform.position - new Vector2(0.5f, 0f), new Vector2(1f, 3f));
                xMin = Mathf.Min(xMin, r.xMin); xMax = Mathf.Max(xMax, r.xMax);
                yMin = Mathf.Min(yMin, r.yMin); yMax = Mathf.Max(yMax, r.yMax);
            }
            xMin -= CorridorOverlap; xMax += CorridorOverlap;
            yMin -= CorridorPadding; yMax += CorridorPadding;
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        private static void CreateZone(Transform parent, string id, Rect rect)
        {
            var go = new GameObject("Confiner_" + id);
            go.transform.SetParent(parent, false);
            go.transform.position = rect.center;
            int layer = LayerMask.NameToLayer(Layers.RoomTrigger);
            if (layer >= 0) go.layer = layer;

            var poly = go.AddComponent<PolygonCollider2D>();
            poly.isTrigger = true;
            Vector2 h = rect.size * 0.5f;
            poly.points = new[] { new Vector2(-h.x, -h.y), new Vector2(h.x, -h.y), new Vector2(h.x, h.y), new Vector2(-h.x, h.y) };

            go.AddComponent<ConfinerZone>().Setup(id, poly);
        }
    }
}
