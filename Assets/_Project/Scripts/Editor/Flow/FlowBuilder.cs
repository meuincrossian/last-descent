using System.Collections.Generic;
using System.IO;
using System.Linq;
using LastDescent.Core;
using LastDescent.Flow;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace LastDescent.EditorTools
{
    /// <summary>
    /// (Re)creates the Flow feature's ScriptableObjects, textures, materials and prefabs. Idempotent.
    /// Run: <c>-executeMethod LastDescent.EditorTools.FlowBuilder.Build -quit</c>. Never touches scenes.
    /// </summary>
    public static class FlowBuilder
    {
        public const string DataDir = "Assets/_Project/Data/Flow";
        public const string TexDir = DataDir + "/Textures";
        public const string PrefabDir = "Assets/_Project/Prefabs/Flow";
        private const string Tileset = "Assets/Art/AncientDungeon/ancient_dungeon_tileset_32.png";
        private const string CrystalSprite = "Assets/Art/AncientDungeon/Themes/Crystals/crystal_m.png";
        private const string MerchantPrefab = "Assets/LastDescentCharacterPack/Prefabs/Merchant.prefab";

        private static readonly (string id, string name, Color color)[] ShardSpecs =
        {
            ("Ember", "Shard I: Ember", new Color(1f, 0.55f, 0.15f)),
            ("Arcane", "Shard II: Arcane", new Color(0.45f, 0.55f, 1f)),
            ("Crimson", "Shard III: Crimson", new Color(0.9f, 0.12f, 0.2f)),
            ("Abyss", "Shard IV: Abyss", new Color(0.6f, 0.2f, 0.85f)),
        };

        [MenuItem("LastDescent/Build/Flow")]
        public static void Build()
        {
            EnsureDir(DataDir); EnsureDir(TexDir); EnsureDir(PrefabDir);

            var glowTex = MakeSprite("glow", 32, 32, GlowPixels, false);
            var runeTex = MakeSprite("rune_line", 64, 16, RunePixels, true);
            var sealTex = MakeSprite("ancient_seal", 48, 48, SealPixels, false);
            var mapTex = MakeSprite("map_projection", 96, 64, MapPixels, false);
            var glowMat = MakeMaterial("FlowGlow", glowTex.texture);
            var runeMat = MakeMaterial("FlowRuneLine", runeTex.texture);

            var tuning = Asset<FlowTuning>($"{DataDir}/FlowTuning.asset");
            var shards = new ShardDefinition[4];
            for (int i = 0; i < 4; i++)
            {
                var spec = ShardSpecs[i];
                var sprite = MakeSprite($"shard_{spec.id.ToLower()}", 16, 16, (x, y) => ShardPixel(x, y, spec.color, i), false);
                shards[i] = Asset<ShardDefinition>($"{DataDir}/Shard_{spec.id}.asset");
                shards[i].EditorSet(i, spec.name, spec.color, sprite);
                EditorUtility.SetDirty(shards[i]);
            }

            var lobbyWeapons = Asset<ItemPool>($"{DataDir}/ItemPool_LobbyWeapons.asset");
            var lobbyArmor = Asset<ItemPool>($"{DataDir}/ItemPool_LobbyArmor.asset");
            var attackChest = Asset<ItemPool>($"{DataDir}/ItemPool_AttackChest.asset");
            var defenseChest = Asset<ItemPool>($"{DataDir}/ItemPool_DefenseChest.asset");
            var shop = Asset<ShopPool>($"{DataDir}/ShopPool_Trader.asset");
            FillPoolsFromProject(lobbyWeapons, lobbyArmor, attackChest, defenseChest, shop);

            var pickup = BuildShardPickup(glowMat, shards[0].Sprite);
            var guideLine = Save(BuildGuideLine(new GameObject("GuideLine"), runeMat, glowMat), "GuideLine");
            Save(BuildSealCore(glowMat), "SealCore");
            var chestA = BuildChest("RoleChest_Attack", PlayerRole.Attacker, attackChest, glowMat, new Color(1f, 0.5f, 0.3f));
            var chestD = BuildChest("RoleChest_Defense", PlayerRole.Defender, defenseChest, glowMat, new Color(0.3f, 0.8f, 1f));
            Save(BuildLobbyRack(lobbyWeapons, lobbyArmor), "LobbyRack");
            Save(BuildPedestal(shop), "ShopPedestal");
            Save(BuildTrader(shop), "Trader");
            Save(BuildResonance(glowMat), "ResonanceFX");
            Save(BuildAssembly(glowMat, sealTex, mapTex, pickup), "SealAssemblyFX");
            Save(BuildDirector(tuning, shards, pickup, chestA, chestD, runeMat, glowMat), "RunDirector");

            AssetDatabase.SaveAssets();
            Debug.Log("[LD] FlowBuilder: done.");
        }

        // ───────────────────────────── prefabs

        private static ShardPickupVisual BuildShardPickup(Material glow, Sprite sprite)
        {
            var go = new GameObject("ShardPickup");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite; sr.sortingLayerName = Layers.SortFX; sr.sortingOrder = 10;
            var light = AddLight(go.transform, Color.white, 2.5f, 0f);
            var ps = AddSparkles(go.transform, glow, 0.25f, 12f);
            var v = go.AddComponent<ShardPickupVisual>();
            Set(v, "_sprite", sr); Set(v, "_light", light); Set(v, "_sparkles", ps);
            return Save(go, "ShardPickup").GetComponent<ShardPickupVisual>();
        }

        private static GameObject BuildGuideLine(GameObject go, Material rune, Material glow)
        {
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = rune;
            lr.textureMode = LineTextureMode.Tile;
            lr.sortingLayerName = Layers.SortFloor; lr.sortingOrder = 50;
            lr.alignment = LineAlignment.TransformZ;
            lr.numCapVertices = 2;
            var ps = AddSparkles(go.transform, glow, 0.1f, 10f);
            var line = go.AddComponent<GuideLine>();
            Set(line, "_motes", ps);
            return go;
        }

        private static GameObject BuildSealCore(Material glow)
        {
            var go = new GameObject("SealCore");
            go.layer = Layers.Index(Layers.Player);
            TryTag(go, "SealCore");
            go.AddComponent<NetworkObject>();
            var body = Child(go.transform, "Body", new Vector3(0f, 0.4f));
            var sr = body.gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(CrystalSprite);
            sr.sortingLayerName = Layers.SortObjects;
            var col = go.AddComponent<CircleCollider2D>(); col.radius = 0.45f;
            var health = go.AddComponent<Health>();
            Set(health, "_team", (int)Team.Player); Set(health, "_maxHealth", 300f); Set(health, "_knockbackScale", 0f);
            var light = AddLight(go.transform, new Color(0.5f, 0.8f, 1f), 1.6f, 3f);
            var core = go.AddComponent<SealCore>();
            Set(core, "_body", sr); Set(core, "_light", light); Set(core, "_collider", col);
            return go;
        }

        private static RoleChest BuildChest(string name, PlayerRole role, ItemPool pool, Material glow, Color tint)
        {
            var go = Interactable(name, out var body);
            go.AddComponent<NetworkObject>();
            var sr = body.gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = TileSprite("chest"); sr.sortingLayerName = Layers.SortObjects;
            var light = AddLight(go.transform, tint, 1.2f, 2f);
            var chest = go.AddComponent<RoleChest>();
            Set(chest, "_role", (int)role); Set(chest, "_pool", pool); Set(chest, "_body", sr); Set(chest, "_glow", light);
            return Save(go, name).GetComponent<RoleChest>();
        }

        private static GameObject BuildLobbyRack(ItemPool weapons, ItemPool armors)
        {
            var go = Interactable("LobbyRack", out var body, new Vector2(2f, 1f));
            go.AddComponent<NetworkObject>();
            var left = Child(body, "ShelfL", new Vector3(-0.5f, 0f)).gameObject.AddComponent<SpriteRenderer>();
            left.sprite = TileSprite("shelf_weapons_0_0"); left.sortingLayerName = Layers.SortObjects;
            var right = Child(body, "ShelfR", new Vector3(0.5f, 0f)).gameObject.AddComponent<SpriteRenderer>();
            right.sprite = TileSprite("shelf_weapons_1_0"); right.sortingLayerName = Layers.SortObjects;
            var armorL = Child(body, "ArmorL", new Vector3(1.5f, 0f)).gameObject.AddComponent<SpriteRenderer>();
            armorL.sprite = TileSprite("armor_0_0"); armorL.sortingLayerName = Layers.SortObjects;
            var armorR = Child(body, "ArmorR", new Vector3(2.5f, 0f)).gameObject.AddComponent<SpriteRenderer>();
            armorR.sprite = TileSprite("armor_1_0"); armorR.sortingLayerName = Layers.SortObjects;
            var rack = go.AddComponent<LobbyRack>();
            Set(rack, "_weapons", weapons); Set(rack, "_armors", armors); Set(rack, "_body", left);
            return go;
        }

        private static GameObject BuildPedestal(ShopPool shop)
        {
            var go = Interactable("ShopPedestal", out var body);
            go.AddComponent<NetworkObject>();
            var sr = body.gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = TileSprite("pedestal_0_0"); sr.sortingLayerName = Layers.SortObjects;
            var icon = Child(go.transform, "Icon", new Vector3(0f, 0.75f)).gameObject.AddComponent<SpriteRenderer>();
            icon.sortingLayerName = Layers.SortObjects; icon.sortingOrder = 5;
            var p = go.AddComponent<ShopPedestal>();
            Set(p, "_pool", shop); Set(p, "_icon", icon);
            return go;
        }

        private static GameObject BuildTrader(ShopPool shop)
        {
            var go = Interactable("Trader", out _);
            go.AddComponent<NetworkObject>();
            var t = go.AddComponent<Trader>();
            Set(t, "_pool", shop);
            Set(t, "_merchantVisual", AssetDatabase.LoadAssetAtPath<GameObject>(MerchantPrefab));
            return go;
        }

        private static GameObject BuildResonance(Material glow)
        {
            var go = new GameObject("ResonanceFX");
            var origins = new Transform[3];
            for (int i = 0; i < 3; i++)
                origins[i] = Child(go.transform, $"Origin{i}", new Vector3(-3f + i * 3f, i == 1 ? 3.5f : -3f));
            var gateLight = AddLight(go.transform, new Color(1f, 0.9f, 0.6f), 0f, 4f);
            gateLight.enabled = false;
            var fx = go.AddComponent<ResonanceFX>();
            Set(fx, "_origins", origins); Set(fx, "_beamMaterial", glow); Set(fx, "_gateLight", gateLight);
            return go;
        }

        private static GameObject BuildAssembly(Material glow, Sprite seal, Sprite map, ShardPickupVisual pickup)
        {
            var go = new GameObject("SealAssemblyFX");
            var sealSr = Child(go.transform, "Seal", Vector3.zero).gameObject.AddComponent<SpriteRenderer>();
            sealSr.sprite = seal; sealSr.sortingLayerName = Layers.SortFX; sealSr.sortingOrder = 20;
            var sealLight = AddLight(go.transform, new Color(1f, 0.85f, 0.55f), 0f, 6f);
            var altar = Child(go.transform, "Altar", new Vector3(0f, -6f)).gameObject.AddComponent<SpriteRenderer>();
            altar.sprite = TileSprite("pedestal_0_0"); altar.sortingLayerName = Layers.SortObjects;
            var mapSr = Child(go.transform, "MapProjection", new Vector3(0f, 12f)).gameObject.AddComponent<SpriteRenderer>();
            mapSr.sprite = map; mapSr.sortingLayerName = Layers.SortFX; mapSr.color = new Color(0.6f, 0.95f, 1f, 0f);
            mapSr.transform.localScale = Vector3.one * 2f;
            var beam = Child(go.transform, "ProjectionBeam", Vector3.zero).gameObject.AddComponent<LineRenderer>();
            beam.sharedMaterial = glow; beam.widthMultiplier = 0.6f; beam.sortingLayerName = Layers.SortFX;
            beam.startColor = new Color(1f, 0.9f, 0.6f, 0.8f); beam.endColor = new Color(0.6f, 0.95f, 1f, 0.3f);
            var fx = go.AddComponent<SealAssemblyFX>();
            Set(fx, "_shardPrefab", pickup.GetComponent<SpriteRenderer>());
            Set(fx, "_seal", sealSr); Set(fx, "_sealLight", sealLight); Set(fx, "_altar", altar);
            Set(fx, "_altarOpenSprite", TileSprite("pedestal_1_0"));
            Set(fx, "_mapProjection", mapSr); Set(fx, "_projectionBeam", beam);
            return go;
        }

        private static GameObject BuildDirector(FlowTuning tuning, ShardDefinition[] shards, ShardPickupVisual pickup,
            RoleChest chestA, RoleChest chestD, Material rune, Material glow)
        {
            var go = new GameObject("RunDirector");
            go.AddComponent<NetworkObject>();
            var map = go.AddComponent<DungeonMap>();
            var shardSystem = go.AddComponent<ShardSystem>();
            Set(shardSystem, "_shards", shards); Set(shardSystem, "_pickupPrefab", pickup); Set(shardSystem, "_tuning", tuning);
            var survival = go.AddComponent<SurvivalSystem>();
            Set(survival, "_tuning", tuning);
            var guide = go.AddComponent<GuideDirector>();
            var line = BuildGuideLine(Child(go.transform, "GuideLine", Vector3.zero).gameObject, rune, glow);
            Set(guide, "_line", line.GetComponent<GuideLine>());
            var director = go.AddComponent<RunDirector>();
            Set(director, "_tuning", tuning); Set(director, "_map", map); Set(director, "_shards", shardSystem);
            Set(director, "_survival", survival); Set(director, "_guide", guide);
            Set(director, "_attackChestPrefab", chestA); Set(director, "_defenseChestPrefab", chestD);
            return go;
        }

        // ───────────────────────────── item pools

        /// <summary>Fill pools from every ItemDefinition in the project, classified by type and asset name.</summary>
        private static void FillPoolsFromProject(ItemPool lobbyWeapons, ItemPool lobbyArmor, ItemPool attack, ItemPool defense, ShopPool shop)
        {
            var items = AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets/_Project/Data" })
                .Select(g => AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(i => i).Distinct().ToList();
            if (items.Count == 0) { Debug.Log("[LD] FlowBuilder: no ItemDefinition assets yet; pools left as they are."); return; }

            bool Has(ItemDefinition i, params string[] keys)
            {
                string s = (i.GetType().Name + " " + i.name).ToLowerInvariant();
                return keys.Any(s.Contains);
            }
            var potions = items.Where(i => Has(i, "potion")).ToList();
            var armors = items.Where(i => Has(i, "armor", "armour")).ToList();
            var traps = items.Where(i => Has(i, "trap", "spike", "beartrap", "bramble", "saw", "axe", "crossbow")).ToList();
            var weapons = items.Where(i => Has(i, "weapon", "gun", "sword", "bow", "shotgun", "rifle", "cannon", "pistol", "knife", "dagger", "grenade", "bomb", "blaster"))
                .Except(traps).ToList();
            var melee = weapons.Where(i => Has(i, "sword", "knife", "dagger", "melee")).ToList();
            var starter = melee.Where(i => i.Rarity == Rarity.Common).ToList();

            lobbyWeapons.EditorSet(starter.Count > 0 ? starter : melee, 1);
            lobbyArmor.EditorSet(armors.Where(i => i.Rarity == Rarity.Common).DefaultIfEmpty(armors.FirstOrDefault()).Where(i => i), 1);
            attack.EditorSet(weapons.Except(starter).Where(i => !Has(i, "knife", "dagger")).Concat(armors.Where(i => i.Rarity != Rarity.Common)), 2);
            defense.EditorSet(traps.Concat(weapons.Where(i => Has(i, "knife", "dagger"))), 3);
            shop.EditorSet(weapons.Concat(traps).Concat(armors).Select(i => new ShopEntry { Item = i })
                .Concat(potions.Select(i => new ShopEntry { Item = i, Restocks = true })));
            foreach (var o in new Object[] { lobbyWeapons, lobbyArmor, attack, defense, shop }) EditorUtility.SetDirty(o);
            Debug.Log($"[LD] FlowBuilder: pools filled from {items.Count} items (weapons {weapons.Count}, traps {traps.Count}, armor {armors.Count}, potions {potions.Count}).");
        }

        // ───────────────────────────── helpers

        private static GameObject Interactable(string name, out Transform body, Vector2? size = null)
        {
            var go = new GameObject(name) { layer = Layers.Index(Layers.Obstacle) };
            body = Child(go.transform, "Body", Vector3.zero);
            var box = go.AddComponent<BoxCollider2D>();
            box.size = size ?? new Vector2(0.9f, 0.6f);
            if (size.HasValue) box.offset = new Vector2(size.Value.x * 0.5f - 0.5f, 0f);
            var reach = go.AddComponent<CircleCollider2D>();
            reach.isTrigger = true; reach.radius = 1.1f; reach.offset = box.offset;
            return go;
        }

        private static Transform Child(Transform parent, string name, Vector3 local)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = local;
            return t;
        }

        private static Light2D AddLight(Transform parent, Color color, float intensity, float radius)
        {
            var t = Child(parent, "Light", Vector3.zero);
            var l = t.gameObject.AddComponent<Light2D>();
            l.lightType = Light2D.LightType.Point;
            l.color = color; l.intensity = intensity;
            l.pointLightOuterRadius = Mathf.Max(0.5f, radius > 0f ? radius : 2f);
            l.pointLightInnerRadius = 0f;
            return l;
        }

        private static ParticleSystem AddSparkles(Transform parent, Material mat, float size, float rate)
        {
            var t = Child(parent, "Sparkles", Vector3.zero);
            var ps = t.gameObject.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = true; main.startLifetime = 1.2f; main.startSpeed = 0.25f;
            main.startSize = size; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 120;
            main.gravityModifier = -0.02f;
            var emission = ps.emission; emission.rateOverTime = rate;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = 0.3f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = t.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat; r.sortingLayerName = Layers.SortFX;
            return ps;
        }

        private static Sprite TileSprite(string name) =>
            AssetDatabase.LoadAllAssetsAtPath(Tileset).OfType<Sprite>().FirstOrDefault(s => s.name == name);

        private static void TryTag(GameObject go, string tag)
        {
            if (UnityEditorInternal.InternalEditorUtility.tags.Contains(tag)) go.tag = tag;
            else Debug.LogWarning($"[LD] FlowBuilder: tag '{tag}' is missing (ProjectSetup must add it); {go.name} left untagged.");
        }

        private static GameObject Save(GameObject go, string name)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{name}.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        private static T Asset<T>(string path) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a) return a;
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        private static void EnsureDir(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path)!.Replace('\\', '/');
            EnsureDir(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        /// <summary>Set a serialized (private) field by name.</summary>
        public static void Set(Object target, string field, object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p == null) { Debug.LogError($"[LD] FlowBuilder: {target.GetType().Name}.{field} not found"); return; }
            switch (value)
            {
                case Object o: p.objectReferenceValue = o; break;
                case int i: p.intValue = i; break;
                case float f: p.floatValue = f; break;
                case bool b: p.boolValue = b; break;
                case System.Array arr:
                    p.arraySize = arr.Length;
                    for (int k = 0; k < arr.Length; k++) p.GetArrayElementAtIndex(k).objectReferenceValue = arr.GetValue(k) as Object;
                    break;
                default: Debug.LogError($"[LD] FlowBuilder: unsupported value for {field}"); break;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ───────────────────────────── textures & materials

        private static Material MakeMaterial(string name, Texture2D tex)
        {
            string path = $"{DataDir}/{name}.mat";
            var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("Sprites/Default");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
            mat.shader = shader;
            mat.mainTexture = tex;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Sprite MakeSprite(string name, int w, int h, System.Func<int, int, Color> pixel, bool repeat)
        {
            string path = $"{TexDir}/{name}.png";
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) tex.SetPixel(x, y, pixel(x, y));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = 32;
            imp.filterMode = FilterMode.Point;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Color GlowPixels(int x, int y)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(16f, 16f)) / 16f;
            float a = Mathf.Clamp01(1f - d); a *= a;
            return new Color(1f, 1f, 1f, a);
        }

        private static Color RunePixels(int x, int y)
        {
            // Soft band along the length + a rune glyph every 16 px.
            float band = 1f - Mathf.Abs(y - 7.5f) / 8f;
            float a = Mathf.Clamp01(band * band * 0.35f);
            int gx = x % 16, glyph = x / 16;
            bool stroke = glyph switch
            {
                0 => (gx == 7 && y >= 3 && y <= 12) || (y == 8 && gx >= 4 && gx <= 10),
                1 => (gx == 4 && y >= 4 && y <= 11) || (gx - 4 == 11 - y && gx >= 4 && gx <= 11),
                2 => (Mathf.Abs(gx - 7) + Mathf.Abs(y - 8) == 4),
                _ => (gx == 10 && y >= 3 && y <= 12) || (y == 4 && gx >= 5 && gx <= 10) || (y == 11 && gx >= 5 && gx <= 10),
            };
            if (stroke) a = 1f;
            return new Color(1f, 1f, 1f, a);
        }

        private static Color ShardPixel(int x, int y, Color c, int variant)
        {
            float cx = 7.5f, cy = 7.5f, rx = 4.5f + variant * 0.4f, ry = 7f - variant * 0.3f;
            float d = Mathf.Abs(x - cx) / rx + Mathf.Abs(y - cy) / ry;
            if (d > 1f) return Color.clear;
            if (d > 0.82f) return Color.Lerp(c, Color.black, 0.45f);
            bool upperLeft = x <= cx && y >= cy;
            bool lowerRight = x > cx && y < cy;
            var col = upperLeft ? Color.Lerp(c, Color.white, 0.55f) : lowerRight ? Color.Lerp(c, Color.black, 0.25f) : c;
            if (x == 6 && y == 10) col = Color.white;
            return col;
        }

        private static Color SealPixels(int x, int y)
        {
            var p = new Vector2(x + 0.5f - 24f, y + 0.5f - 24f);
            float r = p.magnitude;
            var gold = new Color(1f, 0.85f, 0.45f);
            if (r > 23f) return Color.clear;
            if (r > 21f) return gold;
            if (r > 19.5f) return new Color(0.25f, 0.18f, 0.08f, 1f);
            float ang = Mathf.Atan2(p.y, p.x);
            if (r > 17f) return Mathf.Repeat(ang * 8f / Mathf.PI, 2f) < 0.5f ? gold : new Color(0.4f, 0.3f, 0.15f, 1f);
            int quad = (p.x >= 0 ? 0 : 1) + (p.y >= 0 ? 0 : 2);
            var color = ShardSpecs[new[] { 0, 1, 3, 2 }[quad]].color;
            if (Mathf.Abs(p.x) < 1.2f || Mathf.Abs(p.y) < 1.2f) return gold;
            if (r < 5f) return Color.Lerp(gold, Color.white, 0.5f);
            return Color.Lerp(color, Color.black, r / 40f);
        }

        private static Color MapPixels(int x, int y)
        {
            var line = new Color(0.7f, 1f, 1f, 1f);
            if (x < 2 || y < 2 || x > 93 || y > 61) return line;
            // Coastline: a few sine curves.
            float coast = 30f + 10f * Mathf.Sin(x * 0.13f) + 5f * Mathf.Sin(x * 0.41f + 1f);
            if (Mathf.Abs(y - coast) < 0.8f) return line;
            // Path of dots toward a gate.
            if (y == 18 && x > 10 && x < 70 && x % 4 == 0) return line;
            // Gate icon at (76, 18).
            int gx = x - 76, gy = y - 14;
            if (gx >= -5 && gx <= 5 && gy >= 0 && gy <= 12)
            {
                bool arch = (Mathf.Abs(gx) == 5 && gy <= 8) || (gy > 8 && Mathf.Abs(gx * gx + (gy - 8) * (gy - 8) - 25) < 5);
                if (arch) return line;
                if (gy <= 8 && Mathf.Abs(gx) < 5) return new Color(0.7f, 1f, 1f, 0.35f);
            }
            return new Color(0.4f, 0.8f, 1f, 0.12f);
        }
    }
}
