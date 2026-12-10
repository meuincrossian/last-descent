using System;
using System.IO;
using System.Linq;
using AncientDungeon;
using LastDescent.Boss;
using LastDescent.Core;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace LastDescent.EditorTools
{
    /// <summary>
    /// (Re)creates every Boss asset from code: BossDefinition + attack assets, generated sprites, FX prefabs and the
    /// networked Guardian / ArmorPylon / BossProjectile prefabs. Existing ScriptableObjects keep their tuned values;
    /// prefabs are rebuilt (GUIDs are kept). Run: <c>-executeMethod LastDescent.EditorTools.BossBuilder.Build</c>.
    /// </summary>
    public static class BossBuilder
    {
        public const string DataDir = "Assets/_Project/Data/Boss";
        public const string AttackDir = DataDir + "/Attacks";
        public const string PrefabDir = "Assets/_Project/Prefabs/Boss";
        public const string FxDir = PrefabDir + "/FX";
        public const string ArtDir = PrefabDir + "/Art";

        public const string DefinitionPath = DataDir + "/Guardian.asset";
        public const string GuardianPath = PrefabDir + "/Guardian.prefab";
        public const string PylonPath = PrefabDir + "/ArmorPylon.prefab";
        public const string ProjectilePath = PrefabDir + "/BossProjectile.prefab";

        private const string SkeletonPrefab = "Assets/LastDescentCharacterPack/Prefabs/Skeleton_Sword.prefab";
        private const string PillarController = "Assets/Art/AncientDungeon/Animations/spawn_pillar_loop.controller";
        private const string TilesetSheet = "Assets/Art/AncientDungeon/ancient_dungeon_tileset_32.png";
        private const string SpriteUnlit = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";
        private const string SpriteLit = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Lit-Default.mat";

        private const float VisualScaleUp = 3f;
        private static readonly Color Purple = new(0.62f, 0.28f, 1f, 1f);

        private static Material _unlit, _lit, _particleMat;
        private static Sprite _ring, _disc, _dot;

        /// <summary>Build everything.</summary>
        [MenuItem("LastDescent/Build/Boss")]
        public static void Build()
        {
            foreach (var d in new[] { DataDir, AttackDir, PrefabDir, FxDir, ArtDir }) EnsureFolder(d);
            _unlit = AssetDatabase.LoadAssetAtPath<Material>(SpriteUnlit);
            _lit = AssetDatabase.LoadAssetAtPath<Material>(SpriteLit);

            _ring = MakeSprite(ArtDir + "/boss_ring.png", 128, RingPixel);
            _disc = MakeSprite(ArtDir + "/boss_disc.png", 128, DiscPixel);
            _dot = MakeSprite(ArtDir + "/boss_dot.png", 32, DotPixel);
            _particleMat = MakeParticleMaterial(ArtDir + "/BossParticle.mat");

            var definition = BuildData();
            var circle = BuildCircleTelegraph();
            var line = BuildLineTelegraph();
            var shockwave = BuildShockwave(FxDir + "/Shockwave.prefab", false);
            var burst = BuildShockwave(FxDir + "/BigBurst.prefab", true);
            var projectile = BuildProjectile();
            BuildPylon(burst);
            BuildGuardian(definition, projectile, circle, line, shockwave, burst);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[LD] BossBuilder: done.");
        }

        // ------------------------------------------------------------------ data

        private static BossDefinition BuildData()
        {
            var slam = LoadOrCreate<SlamAttack>(AttackDir + "/Attack_Slam.asset", a =>
                Set(a, ("_weight", 3f), ("_cooldown", 3.5f), ("_maxRange", 7f), ("_windup", 0.9f), ("_execute", 0.1f), ("_recover", 0.9f)));
            var ring = LoadOrCreate<ProjectileRing>(AttackDir + "/Attack_ProjectileRing.asset", a =>
                Set(a, ("_weight", 2f), ("_cooldown", 5f), ("_windup", 0.8f), ("_execute", 0.1f), ("_recover", 0.7f)));
            var charge = LoadOrCreate<ChargeAttack>(AttackDir + "/Attack_Charge.asset", a =>
                Set(a, ("_weight", 2f), ("_cooldown", 6f), ("_minRange", 4f), ("_windup", 1.0f), ("_recover", 1.1f)));
            var summon = LoadOrCreate<SummonPulse>(AttackDir + "/Attack_SummonPulse.asset", a =>
                Set(a, ("_weight", 1f), ("_cooldown", 14f), ("_windup", 1.0f), ("_execute", 0.1f), ("_recover", 0.8f)));

            var def = LoadOrCreate<BossDefinition>(DefinitionPath, null);
            if (def.Attacks.Count == 0 || def.Attacks.Any(a => !a))
            {
                def.EditorSetAttacks(new BossAttack[] { slam, ring, charge, summon });
                EditorUtility.SetDirty(def);
            }
            return def;
        }

        // ------------------------------------------------------------------ FX prefabs

        private static CircleTelegraph BuildCircleTelegraph()
        {
            var root = new GameObject("CircleTelegraph");
            var t = root.AddComponent<CircleTelegraph>();
            var ring = AddSprite(root.transform, "Ring", _ring, _unlit, Layers.SortFloor, 501, Color.red);
            var fill = AddSprite(root.transform, "Fill", _disc, _unlit, Layers.SortFloor, 500, Color.red);
            SetRefs(t, ("_ring", ring), ("_fill", fill));
            return Save(root, FxDir + "/CircleTelegraph.prefab").GetComponent<CircleTelegraph>();
        }

        private static LineTelegraph BuildLineTelegraph()
        {
            var root = new GameObject("LineTelegraph");
            var t = root.AddComponent<LineTelegraph>();
            var outline = AddLine(root.transform, "Outline", Layers.SortFloor, 500, 1f);
            var fill = AddLine(root.transform, "Fill", Layers.SortFloor, 501, 1f);
            SetRefs(t, ("_outline", outline), ("_fill", fill));
            return Save(root, FxDir + "/LineTelegraph.prefab").GetComponent<LineTelegraph>();
        }

        private static ShockwaveFx BuildShockwave(string path, bool withParticles)
        {
            var root = new GameObject(Path.GetFileNameWithoutExtension(path));
            var fx = root.AddComponent<ShockwaveFx>();
            var ring = AddSprite(root.transform, "Ring", _ring, _unlit, Layers.SortFX, 10, Purple);
            ParticleSystem ps = null;
            if (withParticles)
            {
                ps = AddParticles(root.transform, "Particles", Layers.SortFX, 11);
                var main = ps.main;
                main.loop = false;
                main.playOnAwake = false;
                main.duration = 0.4f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 7f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.5f);
                main.maxParticles = 120;
                var emission = ps.emission;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 60) });
                var vol = ps.limitVelocityOverLifetime;
                vol.enabled = true;
                vol.limit = 1.5f;
                vol.dampen = 0.15f;
            }
            SetRefs(fx, ("_ring", ring), ("_particles", ps));
            Set(fx, ("_duration", withParticles ? 0.7f : 0.45f));
            return Save(root, path).GetComponent<ShockwaveFx>();
        }

        // ------------------------------------------------------------------ projectile

        private static BossProjectile BuildProjectile()
        {
            var root = new GameObject("BossProjectile") { layer = Layers.Index(Layers.EnemyProjectile) };
            root.AddComponent<NetworkObject>();
            var body = root.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Dynamic;
            body.gravityScale = 0f;
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var col = root.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.22f;
            root.AddComponent<BossProjectile>();

            var core = AddSprite(root.transform, "Visual", _dot, _unlit, Layers.SortFX, 5, new Color(1f, 0.4f, 0.9f, 1f));
            core.transform.localScale = Vector3.one * 0.6f;
            var trail = root.AddComponent<TrailRenderer>();
            trail.time = 0.18f;
            trail.widthMultiplier = 0.3f;
            trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            trail.sharedMaterial = _unlit;
            trail.colorGradient = Fade(new Color(0.9f, 0.3f, 1f, 0.8f));
            trail.sortingLayerName = Layers.SortFX;
            trail.sortingOrder = 4;
            return Save(root, ProjectilePath).GetComponent<BossProjectile>();
        }

        // ------------------------------------------------------------------ pylon

        private static void BuildPylon(ShockwaveFx breakFx)
        {
            var root = new GameObject("ArmorPylon") { layer = Layers.Index(Layers.Enemy) };
            root.AddComponent<NetworkObject>();
            var body = root.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Static;
            var box = root.AddComponent<BoxCollider2D>();
            box.size = new Vector2(1.8f, 1.2f);
            box.offset = new Vector2(0f, 0.1f);
            var health = root.AddComponent<Health>();
            Set(health, ("_team", (int)Team.Enemy), ("_maxHealth", 320f), ("_knockbackScale", 0f));
            root.AddComponent<SortingGroup>();
            root.AddComponent<YSortOrder>();
            var pylon = root.AddComponent<ArmorPylon>();

            // Visual: the map pack's 3×3-tile spawn pillar, animated by its own controller, tinted violet.
            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);
            var animator = visual.AddComponent<Animator>();
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(PillarController);
            var tiles = AssetDatabase.LoadAllAssetsAtPath(TilesetSheet).OfType<Sprite>().ToArray();
            var parts = new SpriteRenderer[9];
            for (int r = 0; r < 3; r++)
            for (int c = 0; c < 3; c++)
            {
                var sprite = tiles.FirstOrDefault(s => s.name == $"spawn_pillar_{r}_{c}");
                var sr = AddSprite(visual.transform, $"r{r}c{c}", sprite, _lit, Layers.SortObjects, 0, Color.white);
                sr.transform.localPosition = new Vector3(c - 1, 2 - r, 0f);
                parts[r * 3 + c] = sr;
            }

            var glowGo = new GameObject("Glow");
            glowGo.transform.SetParent(root.transform, false);
            glowGo.transform.localPosition = new Vector3(0f, 2f, 0f);
            var glow = AddLight(glowGo, Purple, 1.6f, 4.5f);
            var flicker = glowGo.AddComponent<FlickerLight2D>();
            flicker.mode = FlickerLight2D.Mode.Pulse;

            var tether = AddLine(root.transform, "Tether", Layers.SortObjects, 20, 0.14f);
            tether.startColor = tether.endColor = new Color(0.7f, 0.35f, 1f, 0.5f);
            tether.enabled = false;

            SetRefs(pylon, ("_tether", tether), ("_glow", glow), ("_animator", animator), ("_breakFx", breakFx));
            SetArray(pylon, "_tintedParts", parts.Cast<Object>().ToArray());
            Save(root, PylonPath);
        }

        // ------------------------------------------------------------------ guardian

        private static void BuildGuardian(BossDefinition def, BossProjectile projectile, CircleTelegraph circle,
            LineTelegraph line, ShockwaveFx shockwave, ShockwaveFx burst)
        {
            var root = new GameObject("Guardian") { layer = Layers.Index(Layers.Enemy) };
            root.AddComponent<NetworkObject>();
            var nt = root.AddComponent<NetworkTransform>();
            nt.AuthorityMode = NetworkTransform.AuthorityModes.Server;
            nt.SyncPositionZ = false;
            nt.SyncRotAngleX = nt.SyncRotAngleY = nt.SyncRotAngleZ = false;
            nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;
            nt.Interpolate = true;

            var body = root.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Dynamic;
            body.gravityScale = 0f;
            body.mass = 50f;
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            // Clients: kinematic body driven by the server's NetworkTransform (like enemies), so local physics can't
            // shove or desync the boss.
            root.AddComponent<NetworkRigidbody2D>();
            var col = root.AddComponent<CircleCollider2D>();
            col.radius = 1.2f;
            col.offset = new Vector2(0f, 0.6f);

            var health = root.AddComponent<Health>();
            Set(health, ("_team", (int)Team.Enemy), ("_maxHealth", def.MaxHealth), ("_knockbackScale", 0f));
            root.AddComponent<SortingGroup>();
            var ysort = root.AddComponent<YSortOrder>();
            ysort.dynamic = true;
            var guardian = root.AddComponent<Guardian>();
            var fx = root.AddComponent<BossFx>();

            // Visual (swappable): pack Skeleton_Sword ×3, tinted dark purple.
            var pack = AssetDatabase.LoadAssetAtPath<GameObject>(SkeletonPrefab);
            var packRenderer = pack ? pack.GetComponentInChildren<SpriteRenderer>() : null;
            var packAnimator = pack ? pack.GetComponentInChildren<Animator>() : null;
            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);
            visual.transform.localScale = (pack ? pack.transform.localScale : Vector3.one * 2.6f) * VisualScaleUp;
            var sr = visual.AddComponent<SpriteRenderer>();
            sr.sprite = packRenderer ? packRenderer.sprite : null;
            sr.sharedMaterial = _lit;
            sr.sortingLayerName = Layers.SortObjects;
            sr.color = new Color(0.85f, 0.7f, 1f, 1f);
            var animator = visual.AddComponent<Animator>();
            animator.runtimeAnimatorController = packAnimator ? packAnimator.runtimeAnimatorController : null;
            var gv = visual.AddComponent<GuardianVisual>();

            // Aura particles (dark wisps rising around the feet).
            var aura = AddParticles(root.transform, "Aura", Layers.SortObjects, -1);
            {
                var main = aura.main;
                main.loop = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.7f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.45f, 0.12f, 0.7f, 0.7f), new Color(0.12f, 0f, 0.2f, 0.6f));
                main.maxParticles = 200;
                var emission = aura.emission;
                emission.rateOverTime = 28f;
                var shape = aura.shape;
                shape.radius = 1.3f;
                var vel = aura.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.World;
                // All three axes must use the same curve mode (else Unity warns every frame).
                vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.y = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
                vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            }

            var glowGo = new GameObject("Glow");
            glowGo.transform.SetParent(root.transform, false);
            glowGo.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            var glow = AddLight(glowGo, Purple, 1.3f, 6.5f);

            var shield = new GameObject("Shield");
            shield.transform.SetParent(root.transform, false);
            shield.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            var bubble = AddSprite(shield.transform, "Bubble", _disc, _unlit, Layers.SortObjects, 5, Purple);
            bubble.transform.localScale = Vector3.one * 2.4f;
            var shieldVisual = shield.AddComponent<ArmorShieldVisual>();

            SetRefs(gv, ("_sprite", sr), ("_animator", animator), ("_aura", aura));
            SetRefs(shieldVisual, ("_bubble", bubble));
            SetRefs(fx, ("_circleTelegraph", circle), ("_lineTelegraph", line), ("_shockwave", shockwave), ("_bigBurst", burst), ("_glow", glow));
            SetRefs(guardian, ("_definition", def), ("_projectilePrefab", projectile), ("_visual", gv), ("_shield", shieldVisual), ("_fx", fx));
            Set(guardian, ("_bodyRadius", 1.2f));
            Save(root, GuardianPath);
        }

        // ------------------------------------------------------------------ helpers

        private static SpriteRenderer AddSprite(Transform parent, string name, Sprite sprite, Material mat, string layer, int order, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            if (mat) sr.sharedMaterial = mat;
            sr.sortingLayerName = layer;
            sr.sortingOrder = order;
            sr.color = color;
            return sr;
        }

        private static LineRenderer AddLine(Transform parent, string name, string layer, int order, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.widthMultiplier = width;
            lr.numCapVertices = 4;
            lr.sharedMaterial = _unlit;
            lr.sortingLayerName = layer;
            lr.sortingOrder = order;
            lr.textureMode = LineTextureMode.Stretch;
            lr.alignment = LineAlignment.TransformZ;
            return lr;
        }

        private static ParticleSystem AddParticles(Transform parent, string name, string layer, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.5f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(Fade(Color.white));
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = _particleMat;
            r.sortingLayerName = layer;
            r.sortingOrder = order;
            return ps;
        }

        private static Light2D AddLight(GameObject go, Color color, float intensity, float radius)
        {
            var light = go.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.pointLightOuterRadius = radius;
            light.pointLightInnerRadius = radius * 0.15f;
            light.falloffIntensity = 0.6f;
            light.targetSortingLayers = SortingLayer.layers.Select(l => l.id).ToArray();
            return light;
        }

        private static Gradient Fade(Color c)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                new[] { new GradientAlphaKey(c.a, 0f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        private static GameObject Save(GameObject root, string path)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static T LoadOrCreate<T>(string path, Action<T> init) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            init?.Invoke(asset);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void Set(Object target, params (string field, object value)[] values)
        {
            var so = new SerializedObject(target);
            foreach (var (field, value) in values)
            {
                var p = so.FindProperty(field);
                if (p == null) { Debug.LogError($"[LD] BossBuilder: {target.GetType().Name}.{field} not found"); continue; }
                switch (value)
                {
                    case float f: p.floatValue = f; break;
                    case int i when p.propertyType == SerializedPropertyType.Enum: p.enumValueIndex = i; break;
                    case int i: p.intValue = i; break;
                    case bool b: p.boolValue = b; break;
                    case Color c: p.colorValue = c; break;
                    case Object o: p.objectReferenceValue = o; break;
                    case null: p.objectReferenceValue = null; break;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetRefs(Object target, params (string field, Object value)[] values) =>
            Set(target, values.Select(v => (v.field, (object)v.value)).ToArray());

        private static void SetArray(Object target, string field, Object[] items)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            p.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)!.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        // ---------- generated textures (2 world units wide: PPU = size / 2)

        private static Sprite MakeSprite(string path, int size, Func<float, Color> pixelByRadius)
        {
            if (!File.Exists(path))
            {
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    tex.SetPixel(x, y, pixelByRadius(Mathf.Sqrt(dx * dx + dy * dy)));
                }
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path);
            }
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = size / 2f;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Color RingPixel(float r)
        {
            float a = Mathf.Clamp01(1f - Mathf.Abs(r - 0.93f) / 0.07f);
            float inner = r < 1f ? Mathf.Clamp01((r - 0.6f) / 0.4f) * 0.25f : 0f;
            return new Color(1f, 1f, 1f, Mathf.Max(a, inner));
        }

        private static Color DiscPixel(float r) =>
            new(1f, 1f, 1f, r > 1f ? 0f : Mathf.Lerp(0.55f, 1f, r * r) * Mathf.Clamp01((1f - r) / 0.04f));

        private static Color DotPixel(float r) => new(1f, 1f, 1f, Mathf.Exp(-r * r * 4f) * Mathf.Clamp01((1f - r) / 0.1f));

        private static Material MakeParticleMaterial(string path)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(_unlit ? _unlit.shader : Shader.Find("Sprites/Default"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.mainTexture = _dot ? _dot.texture : null;
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
