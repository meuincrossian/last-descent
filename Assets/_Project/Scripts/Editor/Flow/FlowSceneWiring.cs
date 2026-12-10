using System.Collections.Generic;
using System.Linq;
using AncientDungeon;
using LastDescent.Core;
using LastDescent.Flow;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastDescent.EditorTools
{
    /// <summary>
    /// Places the Flow objects into the open game scene and wires them to the art-pack map by name/id:
    /// RunDirector (+ DungeonMap, shards, survival, guide line), Seal Cores and BuildZones for corridors 2 and 3,
    /// chest/defender points, lobby rack, trader + 4 pedestals, resonance and seal-assembly FX.
    /// Idempotent: removes the previous "Flow" root first. Refuses to run on the original art-pack scene.
    /// Run <see cref="FlowBuilder.Build"/> first.
    /// </summary>
    public static class FlowSceneWiring
    {
        private const string OriginalScene = "Assets/Scenes/AncientDungeon.unity";
        private const string TestScene = "Assets/_Project/Scenes/Flow_Test.unity";
        private const float MidY = 33.5f;

        /// <summary>Wire the currently open scene and save it.</summary>
        [MenuItem("LastDescent/Wire/Flow (open scene)")]
        public static void Wire()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path == OriginalScene)
            {
                Debug.LogError("[LD] FlowSceneWiring: refusing to modify the original art-pack scene. Open the game scene (or a copy) first.");
                return;
            }
            WireScene(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[LD] FlowSceneWiring: wired {scene.path}");
        }

        /// <summary>Copy the art-pack scene to Flow_Test.unity, wire it and save (batch-mode friendly).</summary>
        [MenuItem("LastDescent/Wire/Flow test scene")]
        public static void WireTestScene()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Scenes")) AssetDatabase.CreateFolder("Assets/_Project", "Scenes");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TestScene)) AssetDatabase.DeleteAsset(TestScene);
            AssetDatabase.CopyAsset(OriginalScene, TestScene);
            EditorSceneManager.OpenScene(TestScene, OpenSceneMode.Single);
            Wire();
        }

        private static void WireScene(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == "Flow") Object.DestroyImmediate(root);
            var flow = new GameObject("Flow");
            SceneManager.MoveGameObjectToScene(flow, scene);

            var doors = Object.FindObjectsByType<DoorController>(FindObjectsInactive.Include)
                .OrderBy(d => d.transform.position.x).ToArray();
            var rooms = Object.FindObjectsByType<RoomController>(FindObjectsInactive.Include)
                .OrderBy(r => r.roomId).ToArray();
            DoorController Door(int c, string side) => doors.FirstOrDefault(d => d.corridorId == c && d.side == side);
            RoomController Room(int id) => rooms.FirstOrDefault(r => r.roomId == id);
            var bossGate = doors.FirstOrDefault(d => d.isBoss);
            var vestibule = Object.FindObjectsByType<BossVestibuleTrigger>(FindObjectsInactive.Include).FirstOrDefault();
            if (vestibule) vestibule.enabled = false;

            var c2Exit = Door(2, "exit"); var c2Ent = Door(2, "entrance");
            var c3Exit = Door(3, "exit"); var c3Ent = Door(3, "entrance");
            if (!c2Exit || !c2Ent || !c3Exit || !c3Ent || !bossGate)
            {
                Debug.LogError("[LD] FlowSceneWiring: map gates not found (expected Gate_c2/c3 entrance/exit and the boss gate).");
                return;
            }
            float x2 = c2Ent.transform.position.x, x3 = c3Ent.transform.position.x;

            // Points
            var points = Child(flow.transform, "Points", Vector2.zero);
            var attackChest = Child(points, "AttackChestPoint", new Vector2(x2 + 3f, MidY));
            var defenseChest = Child(points, "DefenseChestPoint", new Vector2(x2 - 6f, MidY + 2f));
            var defenderPoint = Child(points, "DefenderCorridorPoint", new Vector2(x2 - 4.5f, MidY));
            var room6 = Room(6);
            var room6Bounds = room6 ? room6.GetComponent<BoxCollider2D>().bounds : new Bounds(new Vector3(186.5f, MidY), Vector3.one * 33f);
            var projection = Child(points, "ProjectionPoint", new Vector2(room6Bounds.center.x, room6Bounds.max.y - 3f));
            var playerStart = Find(scene, "PlayerStart_r1_0") ?? Child(points, "PlayerStart", new Vector2(23.5f, MidY));
            var bossSpawn = Find(scene, "BossSpawn_r6_6");
            var altar = Find(scene, "Chest_r6_7");

            // Seal cores + build zones
            var core2 = Place<SealCore>("SealCore", flow.transform, new Vector2(x2 - 2f, MidY), "SealCore_c2");
            var core3 = Place<SealCore>("SealCore", flow.transform, new Vector2(x3 - 2f, MidY), "SealCore_c3");
            FlowBuilder.Set(core2, "_corridorId", 2);
            FlowBuilder.Set(core3, "_corridorId", 3);
            Zone(flow.transform, 2, c2Exit.transform.position.x, x2);
            Zone(flow.transform, 3, c3Exit.transform.position.x, x3);

            // Lobby, trader
            var lobby = Room(1);
            Vector2 lobbyCenter = lobby ? (Vector2)lobby.transform.position : new Vector2(23.5f, MidY);
            Place<LobbyRack>("LobbyRack", flow.transform, lobbyCenter + new Vector2(1f, 5.5f), "LobbyRack");
            var pedestals = new List<ShopPedestal>();
            for (int i = 1; i <= 4; i++)
            {
                var at = Find(scene, $"ShopItem_r5_{i}");
                if (at) pedestals.Add(Place<ShopPedestal>("ShopPedestal", flow.transform, at.position, $"ShopPedestal_{i}"));
            }
            var traderPoint = Find(scene, "Trader_r5_5");
            var trader = Place<Trader>("Trader", flow.transform, traderPoint ? (Vector2)traderPoint.position : new Vector2(144.5f, 37.5f), "Trader");
            trader.EditorSet(pedestals.ToArray());
            EditorUtility.SetDirty(trader);

            // FX
            var resonance = Place<ResonanceFX>("ResonanceFX", flow.transform,
                vestibule ? (Vector2)vestibule.transform.position : new Vector2(162.5f, MidY), "ResonanceFX");
            var origins = Enumerable.Range(0, 3).Select(i => resonance.transform.Find($"Origin{i}")).ToArray();
            resonance.EditorSet(origins, bossGate.transform);
            EditorUtility.SetDirty(resonance);
            var assembly = Place<SealAssemblyFX>("SealAssemblyFX", flow.transform, room6Bounds.center, "SealAssemblyFX");
            if (altar) assembly.transform.Find("Altar").position = altar.position;
            assembly.transform.Find("MapProjection").position = projection.position;

            // Director
            var director = Place<RunDirector>("RunDirector", flow.transform, Vector2.zero, "RunDirector");
            var map = director.GetComponent<DungeonMap>();
            map.EditorSet(doors, rooms, vestibule ? vestibule.GetComponent<Collider2D>() : null, playerStart,
                attackChest, defenseChest, defenderPoint, bossSpawn, altar, projection);
            var guidePoints = Child(flow.transform, "Guide", Vector2.zero);
            Transform G(string n, Vector2 p) => Child(guidePoints, n, p);
            Transform Pillar(int id) => Room(id) && Room(id).spawner ? Room(id).spawner : G($"Pillar{id}", Room(id) ? (Vector2)Room(id).transform.position : Vector2.zero);
            var routes = new List<GuideRoute>
            {
                new() { Step = GuideStep.ToSplitGate, Role = PlayerRole.None, From = Pillar(2), To = G("SplitGate", new Vector2(x2, MidY)) },
                new() { Step = GuideStep.DefendCorridor2, Role = PlayerRole.Defender, From = G("Corridor2Start", new Vector2(c2Exit.transform.position.x + 1f, MidY)), To = core2.transform },
                new() { Step = GuideStep.AttackerToRoom4, Role = PlayerRole.Attacker, From = Pillar(3), To = G("Room4Gate", new Vector2(x3, MidY)) },
                new() { Step = GuideStep.DefendCorridor3, Role = PlayerRole.Defender, From = G("Room3Entry", new Vector2(x2 + 1f, MidY)), To = core3.transform },
                new() { Step = GuideStep.ToTrader, Role = PlayerRole.None, From = Pillar(4), To = traderPoint ? traderPoint : trader.transform },
                new() { Step = GuideStep.ToBossGate, Role = PlayerRole.None, From = traderPoint ? traderPoint : trader.transform, To = G("BossGate", new Vector2(bossGate.transform.position.x, MidY)) },
            };
            var guide = director.GetComponent<GuideDirector>();
            guide.EditorSet(director.GetComponentInChildren<GuideLine>(), routes);
            director.EditorSet(map, guide, resonance, assembly, trader);
            foreach (var o in new Object[] { map, guide, director }) EditorUtility.SetDirty(o);
        }

        private static T Place<T>(string prefabName, Transform parent, Vector2 position, string name) where T : Component
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{FlowBuilder.PrefabDir}/{prefabName}.prefab");
            if (!prefab) throw new System.InvalidOperationException($"Missing prefab {prefabName}; run FlowBuilder.Build first.");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.position = position;
            return go.GetComponent<T>();
        }

        private static void Zone(Transform parent, int corridorId, float fromX, float toX)
        {
            var go = new GameObject($"BuildZone_c{corridorId}");
            go.transform.SetParent(parent, false);
            int layer = Layers.Index(Layers.RoomTrigger);
            if (layer >= 0) go.layer = layer;
            go.transform.position = new Vector3((fromX + toX) * 0.5f, MidY);
            var box = go.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = new Vector2(Mathf.Abs(toX - fromX) - 1f, 8f);
            var zone = go.AddComponent<BuildZone>();
            FlowBuilder.Set(zone, "_corridorId", corridorId);
        }

        private static Transform Child(Transform parent, string name, Vector2 position)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.position = position;
            return t;
        }

        private static Transform Find(Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var t = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(c => c.name == name);
                if (t) return t;
            }
            return null;
        }
    }
}
