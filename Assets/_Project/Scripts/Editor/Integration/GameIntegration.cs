using System.Collections.Generic;
using System.Linq;
using AncientDungeon;
using LastDescent.Core;
using LastDescent.Enemies;
using LastDescent.FX;
using LastDescent.Integration;
using LastDescent.Net;
using LastDescent.Traps;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastDescent.EditorTools
{
    /// <summary>
    /// Lead integration: runs every feature builder in dependency order, patches the cross-feature prefab
    /// links, registers network prefabs and composes the playable <c>Game.unity</c> from the art-pack map.
    /// Idempotent. Batch: <c>-executeMethod LastDescent.EditorTools.GameIntegration.BuildAll -quit</c>.
    /// </summary>
    public static class GameIntegration
    {
        private const string MapScene = "Assets/Scenes/AncientDungeon.unity";
        private const string GameScene = "Assets/_Project/Scenes/Game.unity";
        private const string Prefabs = "Assets/_Project/Prefabs";
        private const string Data = "Assets/_Project/Data";

        /// <summary>Everything: settings, feature assets, prefab links, network list, scene.</summary>
        [MenuItem("LastDescent/Build/ALL (integration)")]
        public static void BuildAll()
        {
            BuildAssets();
            BuildScene();
            Debug.Log("[LD] Integration: BuildAll done.");
        }

        /// <summary>Settings + every feature builder + cross-feature prefab patches + network prefab list.</summary>
        [MenuItem("LastDescent/Build/Integration - assets only")]
        public static void BuildAssets()
        {
            ProjectSetup.Run();
            CameraSceneWiring.EnsureArtScriptsResolved();

            PresentationBuilder.Build();
            PlayerBuilder.Build();
            TrapsBuilder.Build();
            EnemiesBuilder.Build();
            BossBuilder.Build();
            NetBuilder.Build();     // after Player: creates PlayerBot variant + PlayerSpawner refs
            FlowBuilder.Build();    // last: fills chest/shop pools from every ItemDefinition

            PatchPlayer();
            PatchHitFeedback();
            PatchArmorPylon();
            PatchEnemyDrops();
            RegisterAllItems();
            PatchItemPickups();
            PatchHudDesign();
            RegisterNetworkPrefabs();
            AssetDatabase.SaveAssets();
            Debug.Log("[LD] Integration: assets done.");
        }

        // ---------------------------------------------------------------- prefab patches

        private static void PatchPlayer()
        {
            EditPrefab($"{Prefabs}/Player/Player.prefab", root =>
            {
                var placer = GetOrAdd<TrapPlacer>(root);
                Set(placer, "_loadout", Load<TrapLoadout>($"{Data}/Traps/TrapLoadout.asset"));
                var supply = GetOrAdd<SupplySender>(root);
                Set(supply, "_rules", Load<ScrapRules>($"{Data}/Traps/ScrapRules.asset"));
                Set(supply, "_supplyPickupPrefab", Load<GameObject>($"{Prefabs}/Player/Pickups/EnergyPickup.prefab"));
                GetOrAdd<HitFeedback>(root);
            });
            // The bot variant inherits the components above; make sure the Player feature's bot flag is set too.
            EditPrefab($"{Prefabs}/Bot/PlayerBot.prefab", root =>
            {
                var avatar = root.GetComponent<LastDescent.Player.PlayerAvatar>();
                if (avatar) Set(avatar, "_isBot", true);
            });
        }

        private static void PatchHitFeedback()
        {
            var paths = new List<string>
            {
                $"{Prefabs}/Boss/Guardian.prefab", $"{Prefabs}/Boss/ArmorPylon.prefab", $"{Prefabs}/Flow/SealCore.prefab",
            };
            paths.AddRange(Find("t:Prefab Enemy_", $"{Prefabs}/Enemies"));
            foreach (var p in paths)
                EditPrefab(p, root => { if (root.GetComponent<Health>()) GetOrAdd<HitFeedback>(root); });
        }

        private static void PatchArmorPylon()
        {
            EditPrefab($"{Prefabs}/Boss/ArmorPylon.prefab", root =>
            {
                var pillar = GetOrAdd<EnemySpawnPillar>(root);
                Set(pillar, "_roomId", 6);
                Set(pillar, "_bossPylon", Load<BossPylonDefinition>($"{Data}/Enemies/BossPylon_Default.asset"));
                var telegraph = Load<GameObject>($"{Prefabs}/Enemies/SpawnTelegraph.prefab");
                if (telegraph) Set(pillar, "_telegraphPrefab", telegraph.GetComponent<SpawnTelegraph>());
                Set(pillar, "_ringRadius", 2f);
            });
        }

        private static void PatchEnemyDrops()
        {
            var energy = Load<GameObject>($"{Prefabs}/Player/Pickups/EnergyPickup.prefab");
            var heal = Load<GameObject>($"{Prefabs}/Player/Pickups/HealPickup.prefab");
            foreach (var path in Find("t:EnemyDefinition", $"{Data}/Enemies"))
            {
                var def = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(path);
                var so = new SerializedObject(def);
                var it = so.GetIterator();
                while (it.NextVisible(true))
                {
                    if (it.propertyType != SerializedPropertyType.Generic || it.FindPropertyRelative("PickupPrefab") == null) continue;
                    var label = it.FindPropertyRelative("Label").stringValue.ToLowerInvariant();
                    var prefab = it.FindPropertyRelative("PickupPrefab");
                    if (label.Contains("energy")) prefab.objectReferenceValue = energy;
                    else if (label.Contains("health") || label.Contains("potion")) prefab.objectReferenceValue = heal;
                    // "Weapon / trap item" stays empty: chests and the trader hand out items.
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private const string ItemPickupPath = Prefabs + "/Player/Pickups/ItemPickup.prefab";

        /// <summary>
        /// Generic floor item: role chests and the lobby rack pop their gear out as these (Soul Knight style)
        /// instead of putting it silently into the inventory. Built from the WeaponPickup prefab.
        /// </summary>
        [MenuItem("LastDescent/Build/Integration - item pickups")]
        public static void PatchItemPickups()
        {
            if (!Load<GameObject>(ItemPickupPath))
                AssetDatabase.CopyAsset($"{Prefabs}/Player/Pickups/WeaponPickup.prefab", ItemPickupPath);
            EditPrefab(ItemPickupPath, root =>
            {
                root.name = "ItemPickup";
                var weapon = root.GetComponent<LastDescent.Player.WeaponPickup>();
                if (weapon) Object.DestroyImmediate(weapon);
                var pickup = GetOrAdd<LastDescent.Player.ItemPickup>(root);
                Set(pickup, "_itemDatabase", Load<ItemDatabase>($"{Data}/Player/PlayerItemDatabase.asset"));
                Set(pickup, "_icon", root.GetComponentInChildren<SpriteRenderer>());
            });
            var prefab = Load<GameObject>(ItemPickupPath);
            var no = prefab ? prefab.GetComponent<NetworkObject>() : null;
            if (no) // a copied prefab must get its own network id
            {
                typeof(NetworkObject).GetMethod("OnValidate", System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)?.Invoke(no, null);
                EditorUtility.SetDirty(prefab);
            }
            var component = prefab ? prefab.GetComponent<LastDescent.Player.ItemPickup>() : null;
            foreach (var path in new[] { $"{Prefabs}/Flow/RoleChest_Attack.prefab", $"{Prefabs}/Flow/RoleChest_Defense.prefab" })
                EditPrefab(path, root => Set(root.GetComponent<LastDescent.Flow.RoleChest>(), "_pickupPrefab", component));
            EditPrefab($"{Prefabs}/Flow/LobbyRack.prefab", root => Set(root.GetComponent<LastDescent.Flow.LobbyRack>(), "_pickupPrefab", component));
            RegisterNetworkPrefabs();
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Numbers and links for the HUD design rules (docs/ui/HUD-TECH-SPEC.md §7): 3 weapon slots with only the basic
        /// weapon at start, energy 180, basic weapons free and advanced ones 1 energy per attack, Dash 4 s, Armor
        /// skill on the player, potion 25 %, gold coins that fly to the killer, bot traps on keys 2-4.
        /// </summary>
        [MenuItem("LastDescent/Build/Integration - HUD design rules")]
        public static void PatchHudDesign()
        {
            var db = Load<ItemDatabase>($"{Data}/Player/PlayerItemDatabase.asset");
            var sword = Load<LastDescent.Player.WeaponDefinition>($"{Data}/Player/Weapons/Melee_Sword.asset");
            EditPrefab($"{Prefabs}/Player/Player.prefab", root =>
            {
                var holder = root.GetComponent<LastDescent.Player.WeaponHolder>();
                if (holder)
                {
                    var so = new SerializedObject(holder);
                    var start = so.FindProperty("_startingWeapons");
                    start.arraySize = LastDescent.Player.WeaponHolder.SlotCount;
                    for (int i = 0; i < start.arraySize; i++) start.GetArrayElementAtIndex(i).objectReferenceValue = i == 0 ? sword : null;
                    so.FindProperty("_maxEnergy").intValue = 180;
                    so.FindProperty("_startEnergy").intValue = 180;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                Set(root.GetComponent<TrapPlacer>(), "_itemDatabase", db);
                GetOrAdd<LastDescent.Player.ArmorSkill>(root);
            });
            foreach (var path in Find("t:WeaponDefinition", $"{Data}/Player/Weapons"))
            {
                var w = AssetDatabase.LoadAssetAtPath<LastDescent.Player.WeaponDefinition>(path);
                bool basic = w.name.StartsWith("Melee_"); // sword / dagger are the free starting weapons
                Set(w, "_energyCost", basic ? 0 : 1);
                EditorUtility.SetDirty(w);
            }
            var movement = Load<ScriptableObject>($"{Data}/Player/PlayerMovement.asset");
            Set(movement, "_dodgeCooldown", 4f);
            var potion = Load<ScriptableObject>($"{Data}/Player/Potion_Health.asset");
            Set(potion, "_healFraction", 0.25f);
            var coin = Load<GameObject>($"{Prefabs}/Player/Pickups/GoldPickup.prefab");
            EditPrefab($"{Prefabs}/Player/Pickups/GoldPickup.prefab", root =>
            {
                var pickup = root.GetComponent<LastDescent.Player.CurrencyPickup>();
                Set(pickup, "_magnetRadius", 40f); // gold always flies to its owner
                Set(pickup, "_magnetSpeed", 14f);
            });
            foreach (var path in Find("t:EnemyDefinition", $"{Data}/Enemies"))
            {
                var def = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(path);
                Set(def, "_goldPickup", coin);
                EditorUtility.SetDirty(def);
            }
            var bot = Load<ScriptableObject>($"{Data}/Bot/BotSettings.asset");
            if (bot)
            {
                var so = new SerializedObject(bot);
                var slots = so.FindProperty("TrapSlots");
                slots.arraySize = 3;
                for (int i = 0; i < 3; i++) slots.GetArrayElementAtIndex(i).intValue = i + 2;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(bot);
            }
            EditPrefab($"{Prefabs}/Boss/Guardian.prefab", root =>
            {
                foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var vel = ps.velocityOverLifetime;
                    if (!vel.enabled || vel.y.mode != ParticleSystemCurveMode.TwoConstants) continue;
                    vel.x = new ParticleSystem.MinMaxCurve(vel.x.constant, vel.x.constant);
                    vel.z = new ParticleSystem.MinMaxCurve(vel.z.constant, vel.z.constant);
                }
            });
            AssetDatabase.SaveAssets();
            Debug.Log("[LD] Integration: HUD design rules applied.");
        }

        /// <summary>One database for every item so ids resolve on every machine (weapons, potions, traps...).</summary>
        private static void RegisterAllItems()
        {
            var db = Load<ItemDatabase>($"{Data}/Player/PlayerItemDatabase.asset");
            if (!db) { Debug.LogError("[LD] PlayerItemDatabase.asset missing."); return; }
            foreach (var path in Find("t:ItemDefinition", Data))
                db.Register(AssetDatabase.LoadAssetAtPath<ItemDefinition>(path));
            EditorUtility.SetDirty(db);
        }

        private static void RegisterNetworkPrefabs()
        {
            var list = Load<NetworkPrefabsList>("Assets/DefaultNetworkPrefabs.asset");
            if (!list) { Debug.LogError("[LD] DefaultNetworkPrefabs.asset missing."); return; }
            int added = 0;
            foreach (var path in Find("t:Prefab", Prefabs))
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!go || !go.GetComponent<NetworkObject>()) continue;
                if (list.PrefabList.Any(p => p.Prefab == go)) continue;
                list.Add(new NetworkPrefab { Prefab = go });
                added++;
            }
            EditorUtility.SetDirty(list);
            Debug.Log($"[LD] Integration: {added} network prefabs registered ({list.PrefabList.Count} total).");
        }

        // ---------------------------------------------------------------- scene

        /// <summary>Compose Game.unity from the map scene and wire every feature into it.</summary>
        [MenuItem("LastDescent/Build/Integration - Game scene")]
        public static void BuildScene()
        {
            AssetDatabase.DeleteAsset(GameScene);
            AssetDatabase.CopyAsset(MapScene, GameScene);
            var scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);

            // The map ships demo objects that our systems replace.
            foreach (var name in new[] { "Player (test)", "Attacker (Player)", "Main Camera" })
            {
                var go = GameObject.Find(name);
                if (go) Object.DestroyImmediate(go);
            }

            var systems = new GameObject("[Systems]");
            Instantiate($"{Prefabs}/Net/NetworkBootstrap.prefab", null); // NGO: NetworkManager must be a root object
            var spawner = Instantiate($"{Prefabs}/Net/PlayerSpawner.prefab", systems.transform);
            if (spawner)
            {
                var ps = spawner.GetComponent<PlayerSpawner>();
                Set(ps, "_spawnPoint", GameObject.Find("PlayerStart_r1_0")?.transform);
                Set(ps, "_playerPrefab", Load<GameObject>($"{Prefabs}/Player/Player.prefab"));
                Set(ps, "_botPrefab", Load<GameObject>($"{Prefabs}/Bot/PlayerBot.prefab"));
            }
            var rig = Instantiate($"{Prefabs}/CameraSystem/CameraRig.prefab", systems.transform);
            PlaceRigAtSpawn(rig);
            Instantiate($"{Prefabs}/FX/PresentationFX.prefab", systems.transform);
            Instantiate($"{Prefabs}/Audio/AudioService.prefab", systems.transform);
            new GameObject("GameTime", typeof(GameTime)).transform.SetParent(systems.transform);
            new GameObject("IntegrationHub", typeof(IntegrationHub)).transform.SetParent(systems.transform);

            PlacePillars();

            FlowSceneWiring.Wire();
            BossSceneWiring.Wire();
            CameraSceneWiring.Wire();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            EnemiesNavMeshTool.SetupAndBake(true); // bakes and saves the scene

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(GameScene, true) };
            Debug.Log("[LD] Integration: Game scene built.");
        }

        private static void PlacePillars()
        {
            var root = new GameObject("[Pillars]");
            var rooms = Object.FindObjectsByType<RoomController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            (int room, string prefab)[] table = { (2, "Easy"), (3, "Medium"), (4, "Hard") };
            foreach (var (roomId, tier) in table)
            {
                var rc = rooms.FirstOrDefault(r => r.roomId == roomId);
                var go = Instantiate($"{Prefabs}/Enemies/EnemySpawnPillar_{tier}.prefab", root.transform);
                if (!go || !rc) { Debug.LogError($"[LD] Pillar for room {roomId} not placed."); continue; }
                go.transform.position = rc.spawner ? rc.spawner.position : rc.transform.position;
                var pillar = go.GetComponent<EnemySpawnPillar>();
                var points = rc.enemySpawns != null && rc.enemySpawns.Length > 0
                    ? rc.enemySpawns
                    : Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                        .Where(t => t.name.StartsWith($"EnemySpawn_r{roomId}_")).ToArray();
                Set(pillar, "_roomId", roomId);
                SetArray(pillar, "_spawnPoints", points);
                if (rc.spawnerLight) Set(pillar, "_light", rc.spawnerLight);
            }
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>
        /// Playtest 1 fixes (data side): brighter map, visible projectiles (they sat on the Default sorting layer,
        /// under the floor), energy orbs that fly to the player, slower fire rates, and the potion drink animation.
        /// </summary>
        [MenuItem("LastDescent/Integration/Patch Playtest 1")]
        public static void PatchPlaytest1()
        {
            var unlit = Load<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat");
            int objectsLayer = SortingLayer.NameToID("Objects");

            // Player projectiles: cool white/cyan so they never read as gold; arrows pale and bright.
            var playerShots = new (string name, Color color, float scale)[]
            {
                ("Bullet", new Color(0.55f, 1f, 1f), 1.8f), ("Pellet", new Color(0.55f, 1f, 1f), 1.8f),
                ("Arrow", new Color(1f, 1f, 0.9f), 1.4f), ("Cannonball", new Color(0.8f, 0.95f, 1f), 1.3f),
            };
            foreach (var (name, color, scale) in playerShots)
                EditPrefab($"{Prefabs}/Player/Projectiles/{name}.prefab", root => StyleProjectile(root, unlit, objectsLayer, color, scale));
            // Enemy arrows: brighter but warm red, so players tell them from their own shots.
            foreach (var name in new[] { "EnemyArrow", "EnemyBoneArrow" })
                EditPrefab($"{Prefabs}/Enemies/{name}.prefab", root => StyleProjectile(root, unlit, objectsLayer, new Color(1f, 0.55f, 0.45f), 1.3f));

            EditPrefab($"{Prefabs}/Player/Pickups/EnergyPickup.prefab", root =>
            {
                var pickup = root.GetComponent<LastDescent.Player.Pickup>();
                Set(pickup, "_magnetRadius", 40f); // energy flies to the player like gold
                Set(pickup, "_magnetSpeed", 14f);
            });

            // Fire rates down ~40% (shots per second): less spam, each shot matters more.
            var rates = new Dictionary<string, float>
            {
                ["Gun_Pistol"] = 2.5f, ["Gun_Rifle"] = 5f, ["Gun_Bow"] = 1.1f, ["Gun_Shotgun"] = 1f, ["Gun_Cannon"] = 0.55f,
            };
            foreach (var path in Find("t:WeaponDefinition", $"{Data}/Player/Weapons"))
            {
                var w = AssetDatabase.LoadAssetAtPath<LastDescent.Player.WeaponDefinition>(path);
                if (w && rates.TryGetValue(w.name, out float rate)) { Set(w, "_fireRate", rate); EditorUtility.SetDirty(w); }
            }

            var bottle = AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/UI/Art/Pickup_Potion.png").OfType<Sprite>().FirstOrDefault();
            EditPrefab($"{Prefabs}/Player/Player.prefab", root =>
            {
                var anim = GetOrAdd<LastDescent.Player.PotionDrinkAnimation>(root);
                Set(anim, "_bottle", bottle);
                Set(anim, "_unlitMaterial", unlit);
            });

            // Map brightness: the global 2D light was 0.42.
            var scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
            foreach (var light in Object.FindObjectsByType<UnityEngine.Rendering.Universal.Light2D>(FindObjectsInactive.Include))
                if (light.lightType == UnityEngine.Rendering.Universal.Light2D.LightType.Global)
                {
                    light.intensity = 0.85f;
                    EditorUtility.SetDirty(light);
                }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[LD] Integration: playtest 1 patch applied.");
        }

        private static void StyleProjectile(GameObject root, Material unlit, int sortingLayer, Color color, float scale)
        {
            foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (unlit) sr.sharedMaterial = unlit;
                sr.sortingLayerID = sortingLayer;
                sr.sortingOrder = 120;
                sr.color = color;
                sr.transform.localScale = Vector3.one * scale;
            }
            var trail = GetOrAdd<TrailRenderer>(root);
            trail.time = 0.12f;
            trail.minVertexDistance = 0.05f;
            trail.widthMultiplier = 0.14f * scale;
            trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            trail.colorGradient = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
                alphaKeys = new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) },
            };
            if (unlit) trail.sharedMaterial = unlit;
            trail.sortingLayerID = sortingLayer;
            trail.sortingOrder = 119;
            trail.emitting = true;
        }

        /// <summary>
        /// Playtest 4: the "Dungeon Guardian" sheets (4x4 per action) replace the stand-in skeleton art on the boss.
        /// Sheets are imported at 1024 (frames 256 px) and compressed so the web build stays under the CDN file limit.
        /// </summary>
        [MenuItem("LastDescent/Integration/Patch Guardian Art")]
        public static void PatchGuardianArt()
        {
            const string dir = "Assets/_Project/Art/Boss/DungeonGuardian";
            var names = new[] { "Walk", "RockBlast360", "Charge", "Hit", "Death" };
            var sheets = new Texture2D[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                string path = $"{dir}/{names[i]}.png";
                if (AssetImporter.GetAtPath(path) is TextureImporter ti)
                {
                    ti.textureType = TextureImporterType.Default;
                    ti.alphaIsTransparency = true;
                    ti.mipmapEnabled = false;
                    ti.npotScale = TextureImporterNPOTScale.ToNearest; // 1254 -> 1024: 4x4 frames of 256 px
                    ti.maxTextureSize = 1024;
                    ti.filterMode = FilterMode.Bilinear;
                    ti.wrapMode = TextureWrapMode.Clamp;
                    ti.textureCompression = TextureImporterCompression.Compressed;
                    ti.SaveAndReimport();
                }
                sheets[i] = Load<Texture2D>(path);
                if (!sheets[i]) Debug.LogWarning($"[LD] Guardian art: {path} missing.");
            }

            EditPrefab($"{Prefabs}/Boss/Guardian.prefab", root =>
            {
                // The root SortingGroup sat on the Default sorting layer, which draws under the Floor layer: the whole
                // boss was hidden by the floor (the "Guardian disappears" report). Sort it with characters.
                var group = root.GetComponent<UnityEngine.Rendering.SortingGroup>();
                if (group) { group.sortingLayerName = "Objects"; group.sortingOrder = 0; }
                var visual = root.GetComponentInChildren<LastDescent.Boss.GuardianVisual>(true);
                if (!visual) { Debug.LogWarning("[LD] Guardian has no GuardianVisual."); return; }
                Set(visual, "_walkSheet", sheets[0]);
                Set(visual, "_blastSheet", sheets[1]);
                Set(visual, "_chargeSheet", sheets[2]);
                Set(visual, "_hitSheet", sheets[3]);
                Set(visual, "_deathSheet", sheets[4]);
                Set(visual, "_frameWorldHeight", 4.2f);
                Set(visual, "_unlitMaterial", Load<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat"));
                var so = new SerializedObject(visual);
                so.FindProperty("_tint").colorValue = Color.white; // the new art is already coloured
                so.ApplyModifiedPropertiesWithoutUndo();
                var sr = (SpriteRenderer)so.FindProperty("_sprite").objectReferenceValue;
                if (sr)
                {
                    sr.color = Color.white;
                    sr.sprite = null; // set from the sheet at runtime
                    var t = sr.transform;
                    t.localScale = Vector3.one; // the stand-in skeleton art was scaled 7.8x
                    // Centre the body about 0.8 above the collider centre so the feet sit near its bottom.
                    float parentY = t.parent ? t.parent.position.y - root.transform.position.y : 0f;
                    float parentScale = t.parent ? Mathf.Max(0.01f, t.parent.lossyScale.y) : 1f;
                    t.localPosition = new Vector3(0f, (0.8f - parentY) / parentScale, 0f);
                }
            });
            AssetDatabase.SaveAssets();
            Debug.Log("[LD] Integration: Guardian art patched.");
        }

        /// <summary>
        /// Playtest 4: more pixelfx (MIT) for the boss and enemies. Imports the new sheets like the existing ones
        /// (point filter, no mips, no NPOT scaling) but compressed, and gives each enemy type its attack/death effect.
        /// </summary>
        [MenuItem("LastDescent/Integration/Patch Enemy And Boss FX")]
        public static void PatchEnemyBossFx()
        {
            var ids = new[]
            {
                PixelFxId.Quake, PixelFxId.HeavyLanding, PixelFxId.RuneCircle, PixelFxId.BluntHit,
                PixelFxId.Implosion, PixelFxId.ClawSwipe, PixelFxId.HeavyCleave, PixelFxId.AcidSplash, PixelFxId.SoulRise,
            };
            foreach (var id in ids)
            {
                string path = $"Assets/_Project/Resources/PixelFx/{id}.png";
                if (AssetImporter.GetAtPath(path) is not TextureImporter ti) { Debug.LogWarning($"[LD] FX sheet missing: {path}"); continue; }
                ti.textureType = TextureImporterType.Default;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.filterMode = FilterMode.Point;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.maxTextureSize = 4096;
                // Compressed (all sheet sizes are multiples of 4): the web data file sits near the CDN's 25 MiB cap.
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.SaveAndReimport();
            }

            var fx = new Dictionary<string, (string attack, string death)>
            {
                ["Enemy_Goblin_Dagger"] = (PixelFxId.ClawSwipe, ""),
                ["Enemy_Skeleton_Sword"] = (PixelFxId.HeavyCleave, PixelFxId.SoulRise),
                ["Enemy_Skeleton_Archer"] = ("", PixelFxId.SoulRise),
                ["Enemy_Slime"] = (PixelFxId.AcidSplash, PixelFxId.AcidSplash),
            };
            foreach (var path in Find("t:EnemyDefinition", $"{Data}/Enemies"))
            {
                var def = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(path);
                if (!def || !fx.TryGetValue(def.name, out var e)) continue;
                var so = new SerializedObject(def);
                so.FindProperty("_attackFx").stringValue = e.attack;
                so.FindProperty("_deathFx").stringValue = e.death;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(def);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[LD] Integration: enemy and boss FX patched.");
        }

        /// <summary>
        /// Vivox connection settings for builds (Server / Domain / Token Issuer from Dashboard > Vivox > Credentials,
        /// production). The Editor normally fetches them when its Vivox settings page opens; batchmode builds never do.
        /// Not secrets: players sign in through Unity Authentication, so no token key is stored.
        /// </summary>
        [MenuItem("LastDescent/Integration/Set Vivox Credentials")]
        public static void SetVivoxCredentials()
        {
            var type = System.Type.GetType("Unity.Services.Vivox.Editor.VivoxSettings, Unity.Services.Vivox.Editor");
            var instance = type?.GetProperty("Instance", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public)?.GetValue(null);
            if (instance == null) { Debug.LogError("[LD] Vivox settings not found (is com.unity.services.vivox installed?)."); return; }
            void SetValue(string name, object value) => type.GetProperty(name)?.SetValue(instance, value);
            SetValue("Server", "https://unity.vivox.com/appconfig/18968-lastd-51804");
            SetValue("Domain", "mtu1xp.vivox.com");
            SetValue("TokenIssuer", "18968-lastd-51804");
            SetValue("IsTestMode", false);
            type.GetMethod("Save")?.Invoke(instance, null);
            Debug.Log("[LD] Integration: Vivox credentials set.");
        }

        private static T Load<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path);

        private static IEnumerable<string> Find(string filter, string folder) =>
            AssetDatabase.FindAssets(filter, new[] { folder }).Select(AssetDatabase.GUIDToAssetPath);

        /// <summary>Start the camera over the lobby spawn, so the Game view shows the map before anyone spawns.</summary>
        public static void PlaceRigAtSpawn(GameObject rig)
        {
            var spawn = GameObject.Find("PlayerStart_r1_0");
            if (!rig || !spawn) return;
            var p = spawn.transform.position;
            rig.transform.position = new Vector3(p.x, p.y, 0f);
        }

        private static GameObject Instantiate(string prefabPath, Transform parent)
        {
            var prefab = Load<GameObject>(prefabPath);
            if (!prefab) { Debug.LogError($"[LD] Missing prefab {prefabPath}"); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            return go;
        }

        private static void EditPrefab(string path, System.Action<GameObject> edit)
        {
            if (!Load<GameObject>(path)) { Debug.LogWarning($"[LD] Skip patch, missing {path}"); return; }
            var root = PrefabUtility.LoadPrefabContents(path);
            try { edit(root); PrefabUtility.SaveAsPrefabAsset(root, path); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component =>
            go.TryGetComponent<T>(out var c) ? c : go.AddComponent<T>();

        private static void Set(Object target, string field, object value)
        {
            if (!target) return;
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning($"[LD] {target.GetType().Name}.{field} not found."); return; }
            switch (value)
            {
                case Object o: p.objectReferenceValue = o; break;
                case null: p.objectReferenceValue = null; break;
                case bool b: p.boolValue = b; break;
                case int i: p.intValue = i; break;
                case float f: p.floatValue = f; break;
                default: Debug.LogWarning($"[LD] Unsupported value for {field}"); return;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArray(Object target, string field, IReadOnlyList<Transform> values)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            p.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
