using System.IO;
using LastDescent.Core;
using NavMeshPlus.Components;
using NavMeshPlus.Extensions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace LastDescent.EditorTools
{
    /// <summary>
    /// Adds and bakes a NavMeshPlus surface for the open scene so enemies can path-find.
    /// Usage (lead, on the final scene): open the scene, then menu
    /// <c>LastDescent/Enemies/Setup + Bake NavMesh</c>, or call
    /// <c>EnemiesNavMeshTool.SetupAndBake(true)</c> from another editor script / -executeMethod
    /// <c>LastDescent.EditorTools.EnemiesNavMeshTool.SetupAndBakeActiveScene</c>.
    /// Idempotent: re-running reconfigures the same "NavMesh2D" object and replaces the baked asset.
    /// </summary>
    public static class EnemiesNavMeshTool
    {
        /// <summary>Name of the surface object created in the scene.</summary>
        public const string SurfaceObjectName = "NavMesh2D";
        /// <summary>Tilemap that is walkable.</summary>
        public const string GroundTilemap = "Ground";
        /// <summary>Tilemap that is not walkable.</summary>
        public const string WallsTilemap = "Walls";

        private const int AreaWalkable = 0;
        private const int AreaNotWalkable = 1;

        /// <summary>Menu entry: configure, bake and save the active scene.</summary>
        [MenuItem("LastDescent/Enemies/Setup + Bake NavMesh")]
        public static void SetupAndBakeActiveScene() => SetupAndBake(true);

        /// <summary>
        /// Configure the surface (rotated -90° on X, CollectSources2d, default area Not Walkable),
        /// mark the Ground tilemap walkable, Walls tilemap and Obstacle/Cover prop sprites not walkable, then bake.
        /// </summary>
        /// <param name="save">Write the NavMeshData asset next to the scene and save the scene.</param>
        public static NavMeshSurface SetupAndBake(bool save)
        {
            var scene = SceneManager.GetActiveScene();
            var surface = Object.FindAnyObjectByType<NavMeshSurface>();
            if (!surface)
            {
                var go = new GameObject(SurfaceObjectName);
                SceneManager.MoveGameObjectToScene(go, scene);
                surface = go.AddComponent<NavMeshSurface>();
            }

            var t = surface.transform;
            t.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(-90f, 0f, 0f));
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.RenderMeshes;
            surface.defaultArea = AreaNotWalkable; // only explicitly walkable tiles count
            surface.layerMask = ~0;
            surface.agentTypeID = 0;
            surface.hideEditorLogs = true;

            if (!surface.TryGetComponent(out CollectSources2d collect)) collect = surface.gameObject.AddComponent<CollectSources2d>();
            collect.overrideByGrid = false;
            collect.compressBounds = true;

            int walkable = 0, walls = 0, props = 0;
            foreach (var tilemap in Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Exclude))
            {
                if (tilemap.name == GroundTilemap) { Mark(tilemap.gameObject, AreaWalkable); walkable++; }
                else if (tilemap.name == WallsTilemap) { Mark(tilemap.gameObject, AreaNotWalkable); walls++; }
            }

            int obstacle = LayerMask.NameToLayer(Layers.Obstacle), cover = LayerMask.NameToLayer(Layers.Cover);
            foreach (var col in Object.FindObjectsByType<Collider2D>(FindObjectsInactive.Exclude))
            {
                if (col.isTrigger || (col.gameObject.layer != obstacle && col.gameObject.layer != cover)) continue;
                foreach (var sr in col.GetComponentsInChildren<SpriteRenderer>())
                {
                    Mark(sr.gameObject, AreaNotWalkable);
                    props++;
                }
            }

            surface.BuildNavMesh();
            var tri = NavMesh.CalculateTriangulation();
            Debug.Log($"[LD] NavMesh baked: ground={walkable} walls={walls} propSprites={props} vertices={tri.vertices.Length} triangles={tri.indices.Length / 3}");

            if (save && surface.navMeshData)
            {
                string dir = string.IsNullOrEmpty(scene.path)
                    ? "Assets"
                    : Path.Combine(Path.GetDirectoryName(scene.path)!, Path.GetFileNameWithoutExtension(scene.path));
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, $"NavMesh-{surface.name}.asset").Replace('\\', '/');
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(surface.navMeshData, path);
                EditorUtility.SetDirty(surface);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
            }
            return surface;
        }

        /// <summary>Verification only: open the map scene, bake in memory and log the result. Saves nothing.</summary>
        public static void DryRunOnAncientDungeon()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/AncientDungeon.unity", OpenSceneMode.Single);
            SetupAndBake(false);
            // Room centres left → right: lobby, easy, medium, hard, trader, boss.
            var from = new Vector3(54.5f, 31.5f, 0f);
            foreach (var x in new[] { 23.5f, 85.5f, 116.5f, 144.5f, 186.5f })
            {
                var path = new NavMeshPath();
                bool ok = NavMesh.SamplePosition(from, out var a, 1f, NavMesh.AllAreas) &&
                          NavMesh.SamplePosition(new Vector3(x, 31.5f, 0f), out var b, 1f, NavMesh.AllAreas) &&
                          NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path);
                Debug.Log($"[LD] NavMesh path room2 -> x={x}: {(ok ? path.status.ToString() : "no sample")} corners={path.corners.Length}");
            }
        }

        private static void Mark(GameObject go, int area)
        {
            if (!go.TryGetComponent(out NavMeshModifier mod)) mod = go.AddComponent<NavMeshModifier>();
            mod.overrideArea = true;
            mod.area = area;
            mod.ignoreFromBuild = false;
        }
    }
}
