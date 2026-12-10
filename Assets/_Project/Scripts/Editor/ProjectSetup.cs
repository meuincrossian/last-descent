using LastDescent.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastDescent.EditorTools
{
    /// <summary>
    /// One-click (or <c>-executeMethod LastDescent.EditorTools.ProjectSetup.Run</c>) project configuration:
    /// physics/sorting layers, 2D collision matrix, URP 2D pipeline, input handling, physics 2D defaults.
    /// Safe to run repeatedly.
    /// </summary>
    public static class ProjectSetup
    {
        private const string UrpAssetPath = "Assets/_Project/Settings/UniversalRP.asset";

        // Free physics-layer slots we claim (8..16 are taken by the art pack).
        private static readonly (int index, string name)[] OurLayers =
        {
            (17, Layers.PlayerProjectile),
            (18, Layers.EnemyProjectile),
            (19, Layers.Trap),
            (23, Layers.Pickup),
            (24, Layers.RoomTrigger),
        };

        /// <summary>Apply every setting.</summary>
        [MenuItem("LastDescent/Setup/Configure Project")]
        public static void Run()
        {
            AddTags("SealCore");
            AddPhysicsLayers();
            AddSortingLayers();
            ConfigureCollisionMatrix();
            ConfigurePhysics2D();
            ConfigureRenderPipeline();
            ConfigureInputHandling();
            AssetDatabase.SaveAssets();
            Debug.Log("[ProjectSetup] Done.");
        }

        private static SerializedObject TagManager() =>
            new(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);

        private static void AddTags(params string[] tags)
        {
            var tm = TagManager();
            var list = tm.FindProperty("tags");
            foreach (var tag in tags)
            {
                bool exists = false;
                for (int i = 0; i < list.arraySize; i++) if (list.GetArrayElementAtIndex(i).stringValue == tag) exists = true;
                if (exists) continue;
                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).stringValue = tag;
            }
            tm.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddPhysicsLayers()
        {
            var tm = TagManager();
            var layers = tm.FindProperty("layers");
            foreach (var (index, name) in OurLayers)
            {
                var slot = layers.GetArrayElementAtIndex(index);
                if (string.IsNullOrEmpty(slot.stringValue) || slot.stringValue == name) slot.stringValue = name;
                else Debug.LogWarning($"[ProjectSetup] Layer slot {index} already used by '{slot.stringValue}', '{name}' not added.");
            }
            tm.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddSortingLayers()
        {
            var tm = TagManager();
            var sorting = tm.FindProperty("m_SortingLayers");
            // Desired order (bottom→top) for our layers; existing ones are kept where they are.
            string[] wanted = { Layers.SortFloor, Layers.SortObjects, Layers.SortFX, Layers.SortOverhead };
            foreach (var name in wanted)
            {
                bool exists = false;
                for (int i = 0; i < sorting.arraySize; i++)
                    if (sorting.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == name) exists = true;
                if (exists) continue;

                // Insert before "UI" if present so UI stays on top.
                int insertAt = sorting.arraySize;
                for (int i = 0; i < sorting.arraySize; i++)
                    if (sorting.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == "UI") insertAt = i;

                sorting.InsertArrayElementAtIndex(insertAt);
                var e = sorting.GetArrayElementAtIndex(insertAt);
                e.FindPropertyRelative("name").stringValue = name;
                e.FindPropertyRelative("uniqueID").intValue = (int)(uint)name.GetHashCode();
                e.FindPropertyRelative("locked").intValue = 0;
            }
            tm.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureCollisionMatrix()
        {
            int wall = L(Layers.Wall), cover = L(Layers.Cover), obstacle = L(Layers.Obstacle), hazard = L(Layers.Hazard),
                door = L(Layers.Door), walkable = L(Layers.Walkable), player = L(Layers.Player), enemy = L(Layers.Enemy),
                proj = L(Layers.Projectile), pProj = L(Layers.PlayerProjectile), eProj = L(Layers.EnemyProjectile),
                trap = L(Layers.Trap), pickup = L(Layers.Pickup), room = L(Layers.RoomTrigger);

            int[] ours = { wall, cover, obstacle, hazard, door, walkable, player, enemy, proj, pProj, eProj, trap, pickup, room };
            // Start from "nothing collides" among our layers, then enable what we need.
            foreach (int a in ours)
                foreach (int b in ours)
                    if (a >= 0 && b >= 0) Physics2D.IgnoreLayerCollision(a, b, true);

            void On(int a, int b) { if (a >= 0 && b >= 0) Physics2D.IgnoreLayerCollision(a, b, false); }

            foreach (int body in new[] { player, enemy })
            {
                On(body, wall); On(body, cover); On(body, obstacle); On(body, door); On(body, hazard);
            }
            On(player, enemy);
            On(enemy, enemy);
            On(player, pickup);
            On(player, room);
            On(enemy, trap);
            On(player, trap); // traps ignore players in code; the trigger is still needed for placement checks
            foreach (int p in new[] { pProj, proj }) { On(p, enemy); On(p, wall); On(p, cover); On(p, door); }
            On(eProj, player); On(eProj, wall); On(eProj, cover); On(eProj, door);
            On(proj, player);
        }

        private static void ConfigurePhysics2D()
        {
            Physics2D.gravity = Vector2.zero;
            Physics2D.queriesHitTriggers = true;
            Physics2D.queriesStartInColliders = false;
        }

        private static void ConfigureRenderPipeline()
        {
            var urp = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(UrpAssetPath);
            if (!urp) { Debug.LogError($"[ProjectSetup] Missing {UrpAssetPath}."); return; }
            GraphicsSettings.defaultRenderPipeline = urp;
            for (int i = 0; i < QualitySettings.count; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urp;
            }
        }

        private static void ConfigureInputHandling()
        {
            // 2 = Both: our code uses the Input System, the art pack's demo scripts still use the old Input class.
            var settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0];
            var so = new SerializedObject(settings);
            var prop = so.FindProperty("activeInputHandler");
            if (prop != null && prop.intValue != 2) { prop.intValue = 2; so.ApplyModifiedPropertiesWithoutUndo(); }
            PlayerSettings.runInBackground = true; // needed to test two clients on one machine
        }

        private static int L(string name) => LayerMask.NameToLayer(name);
    }
}
