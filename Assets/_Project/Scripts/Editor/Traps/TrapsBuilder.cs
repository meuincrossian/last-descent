using System.IO;
using LastDescent.Core;
using LastDescent.Traps;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LastDescent.EditorTools
{
    /// <summary>
    /// Rebuilds the Traps data and prefabs from code (idempotent): ScrapRules, six TrapDefinitions,
    /// the TrapLoadout (slots 1..6), six networked trap prefabs and the pooled crossbow bolt.
    /// </summary>
    public static class TrapsBuilder
    {
        private const string DataDir = "Assets/_Project/Data/Traps";
        private const string PrefabDir = "Assets/_Project/Prefabs/Traps";
        private const string ArtDir = "Assets/Art/Traps/";

        private static readonly Color Level2Tint = new(1f, 0.93f, 0.82f, 1f);
        private static readonly Color Level3Tint = new(1f, 0.82f, 0.62f, 1f);

        /// <summary>Create or update every Traps asset.</summary>
        [MenuItem("LastDescent/Build/Traps")]
        public static void Build()
        {
            EnsureFolder(DataDir);
            EnsureFolder(PrefabDir);

            var rules = LoadOrCreate<ScrapRules>($"{DataDir}/ScrapRules.asset");
            var bolt = BuildBolt();

            var defs = new[]
            {
                BuildSpikes(),
                BuildBearTrap(),
                BuildBramble(),
                BuildSawBlade(),
                BuildSpinningAxe(),
                BuildCrossbow(bolt),
            };

            var loadout = LoadOrCreate<TrapLoadout>($"{DataDir}/TrapLoadout.asset");
            var so = new SerializedObject(loadout);
            Set(so, "_slots", defs);
            Set(so, "_rules", rules);
            Set(so, "_cursorSprite", LoadSprite("place_cursor"));
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(loadout);

            AssetDatabase.SaveAssets();
            foreach (var def in defs) RefreshNetworkHash(def.Prefab);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[TrapsBuilder] Built 6 traps, loadout, scrap rules and bolt.");
        }

        // ---------------- Traps ----------------

        private static TrapDefinition BuildSpikes()
        {
            var def = Definition("Spikes", "Bẫy gai", "Spikes thrust up on a rhythm and stab every enemy on the tile.",
                "spikes_3", cost: 20, refund: 0.5f, blocks: false, new[] { Vector2Int.zero },
                Lv(8, 2.2f, duration: 0.9f), Lv(12, 2.0f, duration: 0.9f, tint: Level2Tint, scale: 1.06f),
                Lv(17, 1.8f, duration: 0.9f, tint: Level3Tint, scale: 1.12f));

            var root = Root("Trap_Spikes");
            var visual = Child(root, "Visual");
            var sprite = AddSprite(visual, "Sprite", LoadSprite("spikes_0"), Layers.SortFloor, 5, Vector2.zero);
            Trigger<BoxCollider2D>(root).size = new Vector2(0.8f, 0.8f);
            var trap = root.AddComponent<SpikesTrap>();
            Configure(trap, def, visual, ("_sprite", sprite), ("_frames", LoadSprites("spikes_0", "spikes_1", "spikes_2", "spikes_3")));
            return Finish(root, def);
        }

        private static TrapDefinition BuildBearTrap()
        {
            var def = Definition("BearTrap", "Kẹp gấu", "Single use: snaps on the first enemy, deals heavy damage and pins it until it dies.",
                "beartrap_open", cost: 15, refund: 0.5f, blocks: false, new[] { Vector2Int.zero },
                Lv(25, 0f), Lv(40, 0f, tint: Level2Tint, scale: 1.06f), Lv(60, 0f, tint: Level3Tint, scale: 1.12f));

            var root = Root("Trap_BearTrap");
            var visual = Child(root, "Visual");
            var sprite = AddSprite(visual, "Sprite", LoadSprite("beartrap_open"), Layers.SortFloor, 6, Vector2.zero);
            Trigger<BoxCollider2D>(root).size = new Vector2(0.6f, 0.6f);
            var trap = root.AddComponent<BearTrap>();
            Configure(trap, def, visual, ("_sprite", sprite),
                ("_snapFrames", LoadSprites("beartrap_open", "beartrap_half", "beartrap_closed")));
            return Finish(root, def);
        }

        private static TrapDefinition BuildBramble()
        {
            var def = Definition("Bramble", "Bụi gai sống", "A living bramble: slows enemies by 55% and scratches them over time.",
                "bramble_0", cost: 25, refund: 0.5f, blocks: false, new[] { Vector2Int.zero },
                Lv(2f, 1f, slow: 0.45f, duration: 0.4f),
                Lv(3f, 0.9f, slow: 0.4f, duration: 0.4f, tint: Level2Tint, scale: 1.06f),
                Lv(4.5f, 0.8f, slow: 0.35f, duration: 0.5f, tint: Level3Tint, scale: 1.12f));

            var root = Root("Trap_Bramble");
            YSort(root);
            var visual = Child(root, "Visual");
            var sprite = AddSprite(visual, "Sprite", LoadSprite("bramble_0"), Layers.SortObjects, 0, Vector2.zero);

            var eye = Child(visual, "EyeGlow");
            eye.transform.localPosition = new Vector3(0f, -0.15f, 0f);
            var light = eye.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Point;
            light.color = new Color(1f, 0.38f, 0.2f, 1f);
            light.intensity = 0.55f;
            light.pointLightInnerRadius = 0.1f;
            light.pointLightOuterRadius = 1.3f;

            Trigger<BoxCollider2D>(root).size = new Vector2(0.95f, 0.95f);
            var trap = root.AddComponent<BrambleTrap>();
            Configure(trap, def, visual, ("_sprite", sprite), ("_idleSprite", LoadSprite("bramble_0")),
                ("_openFrames", LoadSprites("bramble_open_1", "bramble_open_2")),
                ("_holdFrames", LoadSprites("bramble_hold_0", "bramble_hold_1")),
                ("_wrapFrames", LoadSprites("vine_wrap_0", "vine_wrap_1", "vine_wrap_2")),
                ("_eyeGlow", light));
            return Finish(root, def);
        }

        private static TrapDefinition BuildSawBlade()
        {
            var def = Definition("SawBlade", "Lưỡi cưa", "A spinning blade runs back and forth along a 3-cell rail.",
                "saw_0", cost: 35, refund: 0.5f, blocks: false,
                new[] { new Vector2Int(-1, 0), Vector2Int.zero, new Vector2Int(1, 0) },
                Lv(6, 0.35f, speed: 2.4f), Lv(9, 0.35f, speed: 2.8f, tint: Level2Tint, scale: 1.06f),
                Lv(13, 0.3f, speed: 3.2f, tint: Level3Tint, scale: 1.12f));

            var root = Root("Trap_SawBlade");
            var visual = Child(root, "Visual");
            for (int i = -1; i <= 1; i++)
                AddSprite(visual, $"Rail{i + 1}", LoadSprite("saw_rail"), Layers.SortFloor, 4, new Vector2(i, 0f));

            var blade = Child(root, "Blade");
            blade.transform.localPosition = new Vector3(0f, -0.02f, 0f);
            var bladeRenderer = blade.AddComponent<SpriteRenderer>();
            bladeRenderer.sprite = LoadSprite("saw_0");
            bladeRenderer.sortingLayerName = Layers.SortObjects;
            YSort(blade);
            var body = Kinematic(blade);
            var hit = Trigger<CircleCollider2D>(blade);
            hit.radius = 0.42f;
            hit.offset = new Vector2(0f, 0.15f);
            blade.AddComponent<TrapTriggerRelay>();

            var trap = root.AddComponent<SawBladeTrap>();
            Configure(trap, def, visual, ("_blade", body), ("_bladeRenderer", bladeRenderer),
                ("_spinFrames", LoadSprites("saw_0", "saw_1", "saw_2")));
            return Finish(root, def);
        }

        private static TrapDefinition BuildSpinningAxe()
        {
            var def = Definition("SpinningAxe", "Rìu xoay", "A double-headed axe spins on a post and cuts everything in its sweep.",
                "axe_arm", cost: 40, refund: 0.5f, blocks: false, new[] { Vector2Int.zero },
                Lv(12, 0.5f, speed: 220f, range: 1.45f), Lv(18, 0.45f, speed: 260f, range: 1.45f, tint: Level2Tint, scale: 1.06f),
                Lv(26, 0.4f, speed: 300f, range: 1.45f, tint: Level3Tint, scale: 1.12f));

            var root = Root("Trap_SpinningAxe");
            var visual = Child(root, "Visual");
            var post = Child(visual, "Post");
            YSort(post);
            AddSprite(post, "PostSprite", LoadSprite("axe_post"), Layers.SortObjects, 0, new Vector2(0f, -0.35f));

            var arm = Child(root, "Arm");
            arm.transform.localPosition = new Vector3(0f, 0.2f, 0f);
            var armRenderer = arm.AddComponent<SpriteRenderer>();
            armRenderer.sprite = LoadSprite("axe_arm");
            armRenderer.sortingLayerName = Layers.SortObjects;
            armRenderer.sortingOrder = 31000; // the blades sweep above heads
            var body = Kinematic(arm);
            foreach (float side in new[] { 1f, -1f })
            {
                var head = Child(arm, side > 0 ? "BladeRight" : "BladeLeft");
                head.transform.localPosition = new Vector3(1.45f * side, 0f, 0f);
                Trigger<CircleCollider2D>(head).radius = 0.45f;
                head.AddComponent<TrapTriggerRelay>();
            }

            var trap = root.AddComponent<SpinningAxeTrap>();
            Configure(trap, def, visual, ("_arm", body));
            return Finish(root, def);
        }

        private static TrapDefinition BuildCrossbow(GameObject boltPrefab)
        {
            var def = Definition("CrossbowTower", "Tháp nỏ", "A stone tower whose crossbow leads its aim and shoots bolts. Walls stop bolts; enemies walk around it.",
                "crossbow_base", cost: 50, refund: 0.5f, blocks: true, new[] { Vector2Int.zero },
                Lv(10, 1.1f, range: 6f, speed: 13f), Lv(15, 0.95f, range: 6.75f, speed: 14f, tint: Level2Tint, scale: 1.06f),
                Lv(22, 0.8f, range: 7.5f, speed: 15f, tint: Level3Tint, scale: 1.12f));

            var root = Root("Trap_CrossbowTower");
            YSort(root);
            var visual = Child(root, "Visual");
            AddSprite(visual, "Base", LoadSprite("crossbow_base"), Layers.SortObjects, 0, new Vector2(0f, -0.5f));
            var head = AddSprite(visual, "Head", LoadSprite("crossbow_head"), Layers.SortObjects, 1, new Vector2(0f, 1.42f));

            var blocker = Child(root, "Blocker");
            blocker.layer = Layers.Index(Layers.Obstacle);
            var box = blocker.AddComponent<BoxCollider2D>();
            box.size = new Vector2(0.9f, 0.7f);
            box.offset = new Vector2(0f, -0.15f);

            var obstacle = root.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.size = Vector3.one;
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;

            var trap = root.AddComponent<CrossbowTowerTrap>();
            Configure(trap, def, visual, ("_head", head.transform), ("_headRenderer", head), ("_boltPrefab", boltPrefab));
            return Finish(root, def);
        }

        private static GameObject BuildBolt()
        {
            var go = new GameObject("CrossbowBolt");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = LoadSprite("crossbow_bolt");
            sr.sortingLayerName = Layers.SortObjects;
            sr.sortingOrder = 32000;
            go.AddComponent<CrossbowBolt>();
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/CrossbowBolt.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        // ---------------- Definitions ----------------

        private static TrapLevelStats Lv(float damage, float cooldown, float range = 0f, float slow = 1f,
            float duration = 0f, float speed = 0f, Color? tint = null, float scale = 1f) => new()
        {
            Damage = damage, Cooldown = cooldown, Range = range, SlowFactor = slow, Duration = duration,
            Speed = speed, Tint = tint ?? Color.white, Scale = scale,
        };

        private static TrapDefinition Definition(string id, string displayName, string description, string ghost,
            int cost, float refund, bool blocks, Vector2Int[] footprint, params TrapLevelStats[] levels)
        {
            var def = LoadOrCreate<TrapDefinition>($"{DataDir}/Trap_{id}.asset");
            var so = new SerializedObject(def);
            Set(so, "_id", "trap." + id.ToLowerInvariant());
            Set(so, "_displayName", displayName);
            Set(so, "_description", description);
            Set(so, "_icon", LoadSprite(ghost));
            Set(so, "_price", cost);
            Set(so, "_ghostSprite", LoadSprite(ghost));
            Set(so, "_footprint", footprint);
            Set(so, "_scrapCost", cost);
            Set(so, "_sellRefund", refund);
            Set(so, "_blocksMovement", blocks);
            var arr = so.FindProperty("_levels");
            arr.arraySize = levels.Length;
            for (int i = 0; i < levels.Length; i++)
            {
                var e = arr.GetArrayElementAtIndex(i);
                var l = levels[i];
                e.FindPropertyRelative(nameof(TrapLevelStats.Damage)).floatValue = l.Damage;
                e.FindPropertyRelative(nameof(TrapLevelStats.Cooldown)).floatValue = l.Cooldown;
                e.FindPropertyRelative(nameof(TrapLevelStats.Range)).floatValue = l.Range;
                e.FindPropertyRelative(nameof(TrapLevelStats.SlowFactor)).floatValue = l.SlowFactor;
                e.FindPropertyRelative(nameof(TrapLevelStats.Duration)).floatValue = l.Duration;
                e.FindPropertyRelative(nameof(TrapLevelStats.Speed)).floatValue = l.Speed;
                e.FindPropertyRelative(nameof(TrapLevelStats.Tint)).colorValue = l.Tint;
                e.FindPropertyRelative(nameof(TrapLevelStats.Scale)).floatValue = l.Scale;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return def;
        }

        // ---------------- Prefab helpers ----------------

        private static GameObject Root(string name)
        {
            var go = new GameObject(name) { layer = Layers.Index(Layers.Trap) };
            go.AddComponent<NetworkObject>();
            return go;
        }

        private static GameObject Child(GameObject parent, string name)
        {
            var go = new GameObject(name) { layer = parent.layer };
            go.transform.SetParent(parent.transform, false);
            return go;
        }

        private static SpriteRenderer AddSprite(GameObject parent, string name, Sprite sprite, string sortingLayer, int order, Vector2 localPos)
        {
            var go = Child(parent, name);
            go.transform.localPosition = localPos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingLayerName = sortingLayer;
            sr.sortingOrder = order;
            return sr;
        }

        private static T Trigger<T>(GameObject go) where T : Collider2D
        {
            var c = go.AddComponent<T>();
            c.isTrigger = true;
            return c;
        }

        private static Rigidbody2D Kinematic(GameObject go)
        {
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            return rb;
        }

        private static void YSort(GameObject go)
        {
            var group = go.AddComponent<SortingGroup>();
            group.sortingLayerName = Layers.SortObjects;
            go.AddComponent<TrapYSort>();
        }

        private static void Configure(Trap trap, TrapDefinition def, GameObject visual, params (string name, object value)[] fields)
        {
            var so = new SerializedObject(trap);
            Set(so, "_definition", def);
            Set(so, "_visual", visual.transform);
            foreach (var (name, value) in fields) Set(so, name, value);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static TrapDefinition Finish(GameObject root, TrapDefinition def)
        {
            string path = $"{PrefabDir}/{root.name}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            var so = new SerializedObject(def);
            Set(so, "_prefab", prefab);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(def);
            return def;
        }

        // ---------------- Asset helpers ----------------

        /// <summary>
        /// NGO assigns a prefab's GlobalObjectIdHash in NetworkObject.OnValidate on the saved asset;
        /// prefabs written from code never get that call, so run it and save the asset.
        /// </summary>
        private static void RefreshNetworkHash(GameObject prefab)
        {
            var no = prefab ? prefab.GetComponent<NetworkObject>() : null;
            if (!no) return;
            typeof(NetworkObject).GetMethod("OnValidate",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)
                ?.Invoke(no, null);
            uint hash = no.PrefabIdHash;
            if (hash == 0) { Debug.LogError($"[TrapsBuilder] {prefab.name} has no GlobalObjectIdHash"); return; }
            var so = new SerializedObject(no);
            so.FindProperty("GlobalObjectIdHash").uintValue = hash;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(no);
            AssetDatabase.SaveAssetIfDirty(prefab);
        }

        private static Sprite LoadSprite(string name)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtDir}{name}.png");
            if (!s) Debug.LogError($"[TrapsBuilder] Missing sprite {ArtDir}{name}.png");
            return s;
        }

        private static Sprite[] LoadSprites(params string[] names)
        {
            var result = new Sprite[names.Length];
            for (int i = 0; i < names.Length; i++) result[i] = LoadSprite(names[i]);
            return result;
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static void Set(SerializedObject so, string name, object value)
        {
            var p = so.FindProperty(name);
            if (p == null) { Debug.LogError($"[TrapsBuilder] {so.targetObject.GetType().Name} has no field {name}"); return; }
            switch (value)
            {
                case null: p.objectReferenceValue = null; break;
                case float f: p.floatValue = f; break;
                case int i: p.intValue = i; break;
                case bool b: p.boolValue = b; break;
                case string s: p.stringValue = s; break;
                case Vector2 v: p.vector2Value = v; break;
                case Color c: p.colorValue = c; break;
                case Vector2Int[] cells:
                    p.arraySize = cells.Length;
                    for (int k = 0; k < cells.Length; k++) p.GetArrayElementAtIndex(k).vector2IntValue = cells[k];
                    break;
                case Object[] objects:
                    p.arraySize = objects.Length;
                    for (int k = 0; k < objects.Length; k++) p.GetArrayElementAtIndex(k).objectReferenceValue = objects[k];
                    break;
                case Object o: p.objectReferenceValue = o; break;
                default: Debug.LogError($"[TrapsBuilder] Unsupported value for {name}: {value.GetType()}"); break;
            }
        }
    }
}
