using System.Collections.Generic;
using System.IO;
using System.Reflection;
using AncientDungeon;
using LastDescent.Core;
using LastDescent.Enemies;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace LastDescent.EditorTools
{
    /// <summary>
    /// (Re)creates every Enemies asset from code: enemy definitions, networked enemy prefabs, projectiles,
    /// spawn telegraph, waves / encounters / corridor pressure / boss pylon data and spawn pillar prefabs.
    /// Idempotent (assets and prefabs are updated in place, GUIDs kept). Never touches scenes.
    /// <c>-executeMethod LastDescent.EditorTools.EnemiesBuilder.Build -quit</c>
    /// </summary>
    public static class EnemiesBuilder
    {
        private const string PrefabDir = "Assets/_Project/Prefabs/Enemies";
        private const string DataDir = "Assets/_Project/Data/Enemies";
        private const string PackPrefabs = "Assets/LastDescentCharacterPack/Prefabs";
        private const string PackAnims = "Assets/LastDescentAnimations/Generated";
        private const string BoltSprite = "Assets/Art/Traps/crossbow_bolt.png";
        private const string RingTexture = DataDir + "/Art/spawn_ring.png";

        private sealed class Spec
        {
            public string Id, Display;
            public EnemyTier Tiers;
            public float Hp, Speed, Accel, KbRes, StunAt, Aggro, CorridorAggro = 3.5f;
            public EnemyAttackType Attack;
            public float Damage, Knockback, Range, HitRadius = 0.7f, Cooldown, Windup, Recover, Lunge, Contact;
            public int Gold, Scrap;
            public float Mass = 1f, BodyRadius = 0.3f;
            public string Projectile;
        }

        private static readonly Spec[] Specs =
        {
            new() { Id = "Slime", Display = "Slime", Tiers = EnemyTier.Easy | EnemyTier.Medium | EnemyTier.BossMinion,
                Hp = 30, Speed = 2.0f, Accel = 20, KbRes = 0f, StunAt = 4f, Aggro = 6.5f, Attack = EnemyAttackType.Melee,
                Damage = 9, Knockback = 3f, Range = 1.1f, HitRadius = 0.75f, Cooldown = 1.5f, Windup = 0.5f, Recover = 0.4f,
                Lunge = 4f, Contact = 6f, Gold = 2, Scrap = 2, Mass = 0.8f, BodyRadius = 0.32f },
            new() { Id = "Goblin_Dagger", Display = "Goblin Cutthroat", Tiers = EnemyTier.Easy | EnemyTier.Medium | EnemyTier.Hard | EnemyTier.BossMinion,
                Hp = 40, Speed = 3.3f, Accel = 30, KbRes = 0.1f, StunAt = 5f, Aggro = 8f, Attack = EnemyAttackType.Melee,
                Damage = 8, Knockback = 2.5f, Range = 0.9f, HitRadius = 0.6f, Cooldown = 0.85f, Windup = 0.3f, Recover = 0.3f,
                Gold = 4, Scrap = 3, Mass = 1f, BodyRadius = 0.28f },
            new() { Id = "Goblin_Archer", Display = "Goblin Archer", Tiers = EnemyTier.Medium | EnemyTier.Hard | EnemyTier.BossMinion,
                Hp = 35, Speed = 2.3f, Accel = 25, KbRes = 0f, StunAt = 4f, Aggro = 9f, CorridorAggro = 5f, Attack = EnemyAttackType.Ranged,
                Damage = 9, Knockback = 2f, Range = 6f, Cooldown = 2.0f, Windup = 0.6f, Recover = 0.4f,
                Gold = 5, Scrap = 3, Mass = 1f, BodyRadius = 0.28f, Projectile = "EnemyArrow" },
            new() { Id = "Skeleton_Sword", Display = "Skeleton Warrior", Tiers = EnemyTier.Medium | EnemyTier.Hard,
                Hp = 90, Speed = 1.8f, Accel = 18, KbRes = 0.6f, StunAt = 7f, Aggro = 7f, Attack = EnemyAttackType.Melee,
                Damage = 15, Knockback = 4.5f, Range = 1.15f, HitRadius = 0.8f, Cooldown = 1.6f, Windup = 0.65f, Recover = 0.5f,
                Gold = 8, Scrap = 5, Mass = 2f, BodyRadius = 0.33f },
            new() { Id = "Skeleton_Archer", Display = "Skeleton Archer", Tiers = EnemyTier.Hard,
                Hp = 55, Speed = 1.9f, Accel = 20, KbRes = 0.3f, StunAt = 6f, Aggro = 9f, CorridorAggro = 5f, Attack = EnemyAttackType.Ranged,
                Damage = 12, Knockback = 2.5f, Range = 7f, Cooldown = 2.3f, Windup = 0.75f, Recover = 0.5f,
                Gold = 7, Scrap = 4, Mass = 1.4f, BodyRadius = 0.3f, Projectile = "EnemyBoneArrow" },
        };

        /// <summary>Build everything.</summary>
        [MenuItem("LastDescent/Build/Enemies")]
        public static void Build()
        {
            EnsureFolder(PrefabDir);
            EnsureFolder(DataDir + "/Art");
            EnsureFolder(DataDir + "/Definitions");
            EnsureFolder(DataDir + "/Waves");

            var ring = BuildRingSprite();
            var telegraph = BuildTelegraph(ring);
            var projectiles = new Dictionary<string, EnemyProjectile>
            {
                ["EnemyArrow"] = BuildProjectile("EnemyArrow", Color.white),
                ["EnemyBoneArrow"] = BuildProjectile("EnemyBoneArrow", new Color(0.85f, 0.95f, 1f)),
            };

            var defs = new Dictionary<string, EnemyDefinition>();
            foreach (var spec in Specs) defs[spec.Id] = BuildEnemy(spec, projectiles);

            var easy = BuildEncounter("Easy", EnemyTier.Easy, 2.5f, 0, new[]
            {
                Wave("Easy_1", 3, 2, E(defs["Slime"], 3, 1), E(defs["Goblin_Dagger"], 1, 2, 1)),
                Wave("Easy_2", 3, 2, E(defs["Slime"], 2, 1), E(defs["Goblin_Dagger"], 1.5f, 2, 1)),
            });
            var mediumPool = new[] { E(defs["Slime"], 2, 1), E(defs["Goblin_Dagger"], 2, 2), E(defs["Goblin_Archer"], 2, 2), E(defs["Skeleton_Sword"], 1, 3, 1) };
            var medium = BuildEncounter("Medium", EnemyTier.Medium, 3f, 1, new[]
            {
                Wave("Medium_1", 4, 2, mediumPool),
                Wave("Medium_2", 5, 3, mediumPool),
                Wave("Medium_3", 6, 3, mediumPool),
            });
            var hardPool = new[] { E(defs["Goblin_Dagger"], 2, 2), E(defs["Goblin_Archer"], 2, 2), E(defs["Skeleton_Sword"], 2, 3, 2), E(defs["Skeleton_Archer"], 2, 3, 2), E(defs["Slime"], 1, 1) };
            var hard = BuildEncounter("Hard", EnemyTier.Hard, 3f, 1, new[]
            {
                Wave("Hard_1", 8, 3, hardPool),
                Wave("Hard_2", 10, 4, hardPool),
                Wave("Hard_3", 11, 5, hardPool),
            });

            var pEasy = BuildPressure("Easy", new TrickleSettings { TotalCount = 12, StartDelay = 4, StartInterval = 8, EndInterval = 5, MinBurst = 1, MaxBurst = 2, MaxAlive = 4 },
                E(defs["Slime"], 3), E(defs["Goblin_Dagger"], 1));
            var pMedium = BuildPressure("Medium", new TrickleSettings { TotalCount = 18, StartDelay = 4, StartInterval = 7, EndInterval = 4, MinBurst = 1, MaxBurst = 2, MaxAlive = 6 },
                E(defs["Slime"], 2), E(defs["Goblin_Dagger"], 2), E(defs["Goblin_Archer"], 1.5f), E(defs["Skeleton_Sword"], 0.7f));
            var pHard = BuildPressure("Hard", new TrickleSettings { TotalCount = 20, StartDelay = 4, StartInterval = 6, EndInterval = 3.5f, MinBurst = 2, MaxBurst = 3, MaxAlive = 7 },
                E(defs["Goblin_Dagger"], 2), E(defs["Goblin_Archer"], 2), E(defs["Skeleton_Sword"], 1), E(defs["Skeleton_Archer"], 1));
            var boss = BuildBossPylon(E(defs["Slime"], 3), E(defs["Goblin_Dagger"], 2), E(defs["Goblin_Archer"], 1));

            BuildPillar("EnemySpawnPillar", 0, null, null, null, telegraph, 2.5f, 6);
            BuildPillar("EnemySpawnPillar_Easy", 2, easy, pEasy, null, telegraph, 2.5f, 6);
            BuildPillar("EnemySpawnPillar_Medium", 3, medium, pMedium, null, telegraph, 2.5f, 6);
            BuildPillar("EnemySpawnPillar_Hard", 4, hard, pHard, null, telegraph, 2.5f, 6);
            BuildPillar("BossPylonSpawner", 6, null, null, boss, telegraph, 1.3f, 4);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[LD] EnemiesBuilder: done.");
        }

        // ---------- enemies ----------

        private static EnemyDefinition BuildEnemy(Spec s, Dictionary<string, EnemyProjectile> projectiles)
        {
            var def = LoadOrCreate<EnemyDefinition>($"{DataDir}/Definitions/Enemy_{s.Id}.asset");
            var visual = AssetDatabase.LoadAssetAtPath<GameObject>($"{PackPrefabs}/{s.Id}.prefab");
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>($"{PackAnims}/{s.Id}/{s.Id}.controller");
            if (!visual) Debug.LogError($"[LD] Missing pack prefab for {s.Id}");

            Set(def, "_displayName", s.Display);
            Set(def, "_visualPrefab", visual);
            Set(def, "_animatorController", controller);
            Set(def, "_tiers", s.Tiers);
            Set(def, "_maxHealth", s.Hp);
            Set(def, "_moveSpeed", s.Speed);
            Set(def, "_acceleration", s.Accel);
            Set(def, "_knockbackResistance", s.KbRes);
            Set(def, "_stunKnockbackThreshold", s.StunAt);
            Set(def, "_stunDuration", 0.45f);
            Set(def, "_aggroRadius", s.Aggro);
            Set(def, "_corridorAggroRadius", s.CorridorAggro);
            Set(def, "_attackType", s.Attack);
            Set(def, "_attackDamage", s.Damage);
            Set(def, "_attackKnockback", s.Knockback);
            Set(def, "_attackRange", s.Range);
            Set(def, "_meleeHitRadius", s.HitRadius);
            Set(def, "_cooldown", s.Cooldown);
            Set(def, "_windup", s.Windup);
            Set(def, "_recover", s.Recover);
            Set(def, "_lungeImpulse", s.Lunge);
            Set(def, "_contactDamage", s.Contact);
            Set(def, "_contactInterval", 0.8f);
            Set(def, "_deathDuration", 0.8f);
            Set(def, "_goldValue", s.Gold);
            Set(def, "_scrapValue", s.Scrap);
            var proj = new ProjectileSettings();
            if (s.Projectile != null)
            {
                proj.Prefab = projectiles[s.Projectile];
                proj.Speed = s.Id == "Skeleton_Archer" ? 10f : 9f;
                proj.Lifetime = s.Range / proj.Speed + 0.4f;
            }
            Set(def, "_projectile", proj);
            // Pickup prefabs belong to another feature: the lead wires PickupPrefab on these lines.
            Set(def, "_dropTable", new List<LootEntry>
            {
                new() { Label = "Energy orb (Attacker ammo)", Chance = s.Attack == EnemyAttackType.Ranged ? 0.45f : 0.35f, MinCount = 1, MaxCount = 2 },
                new() { Label = "Health potion", Chance = 0.04f, MinCount = 1, MaxCount = 1 },
                new() { Label = "Weapon / trap item", Chance = 0.02f, MinCount = 1, MaxCount = 1 },
            });
            EditorUtility.SetDirty(def);

            var prefab = BuildEnemyPrefab(s, def, visual);
            Set(def, "_prefab", prefab);
            EditorUtility.SetDirty(def);
            return def;
        }

        private static GameObject BuildEnemyPrefab(Spec s, EnemyDefinition def, GameObject visualPrefab)
        {
            var root = new GameObject($"Enemy_{s.Id}") { layer = Layers.Index(Layers.Enemy) };
            try
            {
                var body = root.AddComponent<Rigidbody2D>();
                body.bodyType = RigidbodyType2D.Dynamic;
                body.gravityScale = 0f;
                body.freezeRotation = true;
                body.mass = s.Mass;
                body.linearDamping = 3f;
                body.interpolation = RigidbodyInterpolation2D.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

                var col = root.AddComponent<CircleCollider2D>();
                col.radius = s.BodyRadius;
                col.offset = new Vector2(0f, s.BodyRadius * 0.9f);

                root.AddComponent<NetworkObject>();
                var nt = root.AddComponent<NetworkTransform>();
                nt.AuthorityMode = NetworkTransform.AuthorityModes.Server;
                nt.SyncPositionZ = false;
                nt.SyncRotAngleX = nt.SyncRotAngleY = nt.SyncRotAngleZ = false;
                nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;
                nt.Interpolate = true;
                root.AddComponent<NetworkRigidbody2D>();

                var health = root.AddComponent<Health>();
                Set(health, "_team", Team.Enemy);
                Set(health, "_maxHealth", s.Hp);
                Set(health, "_invulnerableAfterHit", 0f);
                Set(health, "_knockbackScale", 1f - s.KbRes);
                root.AddComponent<StatusEffects>();

                var agent = root.AddComponent<NavMeshAgent>();
                agent.agentTypeID = 0;
                agent.radius = s.BodyRadius;
                agent.height = 1f;
                agent.baseOffset = 0f;
                agent.speed = s.Speed;
                agent.acceleration = 100f;
                agent.angularSpeed = 0f;
                agent.stoppingDistance = 0f;
                agent.autoBraking = false;
                agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
                agent.updatePosition = false;
                agent.updateRotation = false;
                agent.updateUpAxis = false;

                var group = root.AddComponent<SortingGroup>();
                group.sortingLayerName = Layers.SortObjects;
                root.AddComponent<YSortOrder>().dynamic = true;

                Animator animator = null;
                SpriteRenderer sprite = null;
                if (visualPrefab)
                {
                    var visual = (GameObject)PrefabUtility.InstantiatePrefab(visualPrefab, root.transform);
                    visual.name = "Visual";
                    visual.transform.localPosition = Vector3.zero;
                    animator = visual.GetComponent<Animator>();
                    sprite = visual.GetComponent<SpriteRenderer>();
                    if (sprite) sprite.sortingLayerName = Layers.SortObjects;
                }

                var netAnim = root.AddComponent<NetworkAnimator>();
                netAnim.Animator = animator;
                netAnim.AuthorityMode = NetworkAnimator.AuthorityModes.Server;

                var enemy = root.AddComponent<Enemy>();
                Set(enemy, "_definition", def);
                Set(enemy, "_animator", animator);
                Set(enemy, "_sprite", sprite);

                return PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/Enemy_{s.Id}.prefab");
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static EnemyProjectile BuildProjectile(string name, Color tint)
        {
            var root = new GameObject(name) { layer = Layers.Index(Layers.EnemyProjectile) };
            try
            {
                var body = root.AddComponent<Rigidbody2D>();
                body.bodyType = RigidbodyType2D.Dynamic;
                body.gravityScale = 0f;
                body.freezeRotation = true;
                body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                body.interpolation = RigidbodyInterpolation2D.Interpolate;

                var sr = root.AddComponent<SpriteRenderer>();
                sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(BoltSprite);
                sr.color = tint;
                sr.sortingLayerName = Layers.SortObjects;
                sr.sortingOrder = 5000;

                var box = root.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = sr.sprite ? (Vector2)sr.sprite.bounds.size : new Vector2(0.5f, 0.2f);
                root.AddComponent<EnemyProjectile>();
                return PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/{name}.prefab").GetComponent<EnemyProjectile>();
            }
            finally { Object.DestroyImmediate(root); }
        }

        // ---------- spawning data ----------

        private static WaveEntry E(EnemyDefinition def, float weight, int cost = 1, int maxPerWave = 0) =>
            new() { Enemy = def, Weight = weight, Cost = cost, MaxPerWave = maxPerWave };

        private static WaveDefinition Wave(string id, int budget, int maxCount, params WaveEntry[] entries)
        {
            var w = LoadOrCreate<WaveDefinition>($"{DataDir}/Waves/Wave_{id}.asset");
            Set(w, "_entries", new List<WaveEntry>(entries));
            Set(w, "_budget", budget);
            Set(w, "_maxCount", maxCount);
            EditorUtility.SetDirty(w);
            return w;
        }

        private static EncounterDefinition BuildEncounter(string id, EnemyTier tier, float delay, int nextAt, WaveDefinition[] waves)
        {
            var e = LoadOrCreate<EncounterDefinition>($"{DataDir}/Encounter_{id}.asset");
            Set(e, "_tier", tier);
            Set(e, "_waves", new List<WaveDefinition>(waves));
            Set(e, "_firstWaveDelay", 0.8f);
            Set(e, "_delayBetweenWaves", delay);
            Set(e, "_nextWaveAtAlive", nextAt);
            EditorUtility.SetDirty(e);
            return e;
        }

        private static CorridorPressureDefinition BuildPressure(string id, TrickleSettings trickle, params WaveEntry[] pool)
        {
            var p = LoadOrCreate<CorridorPressureDefinition>($"{DataDir}/Pressure_{id}.asset");
            Set(p, "_pool", new List<WaveEntry>(pool));
            Set(p, "_trickle", trickle);
            EditorUtility.SetDirty(p);
            return p;
        }

        private static BossPylonDefinition BuildBossPylon(params WaveEntry[] pool)
        {
            var b = LoadOrCreate<BossPylonDefinition>($"{DataDir}/BossPylon_Default.asset");
            Set(b, "_pool", new List<WaveEntry>(pool));
            Set(b, "_trickle", new TrickleSettings { TotalCount = -1, StartDelay = 10f, StartInterval = 9f, EndInterval = 9f, MinBurst = 1, MaxBurst = 1, MaxAlive = 3 });
            Set(b, "_intervalScalePerLevel", 0.7f);
            Set(b, "_burstPerLevel", 1);
            Set(b, "_maxAlivePerLevel", 2);
            EditorUtility.SetDirty(b);
            return b;
        }

        // ---------- pillar + telegraph ----------

        private static void BuildPillar(string name, int roomId, EncounterDefinition enc, CorridorPressureDefinition pressure,
            BossPylonDefinition boss, SpawnTelegraph telegraph, float ringRadius, int ringCount)
        {
            var root = new GameObject(name);
            try
            {
                root.AddComponent<NetworkObject>();
                var pillar = root.AddComponent<EnemySpawnPillar>();
                Set(pillar, "_roomId", roomId);
                Set(pillar, "_encounter", enc);
                Set(pillar, "_pressure", pressure);
                Set(pillar, "_bossPylon", boss);
                Set(pillar, "_telegraphPrefab", telegraph);
                Set(pillar, "_ringRadius", ringRadius);
                Set(pillar, "_ringCount", ringCount);
                PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/{name}.prefab");
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static SpawnTelegraph BuildTelegraph(Sprite ring)
        {
            var root = new GameObject("SpawnTelegraph");
            try
            {
                var sr = root.AddComponent<SpriteRenderer>();
                sr.sprite = ring;
                sr.sortingLayerName = Layers.SortFloor;
                sr.sortingOrder = 100;
                root.AddComponent<SpawnTelegraph>();
                return PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/SpawnTelegraph.prefab").GetComponent<SpawnTelegraph>();
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static Sprite BuildRingSprite()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = (size - 1) / 2f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c; // 0 centre .. 1 edge
                float ring = Mathf.Clamp01(1f - Mathf.Abs(d - 0.85f) / 0.12f);
                float fill = d < 0.85f ? 0.25f * (1f - d) : 0f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(ring + fill)));
            }
            File.WriteAllBytes(RingTexture, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(RingTexture, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(RingTexture);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = size;
            importer.filterMode = FilterMode.Bilinear;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(RingTexture);
        }

        // ---------- helpers ----------

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        /// <summary>Set a private serialized field (walks base classes).</summary>
        private static void Set(object target, string field, object value)
        {
            for (var t = target.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (f == null) continue;
                f.SetValue(target, value);
                if (target is Object o) EditorUtility.SetDirty(o);
                return;
            }
            Debug.LogError($"[LD] EnemiesBuilder: field {field} not found on {target.GetType().Name}");
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path)!.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
