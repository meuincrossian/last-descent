using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

namespace AncientDungeon.EditorTools
{
    /// <summary>
    /// Imports the Tiled "Ancient Dungeon" map into Unity.
    /// Menu: Tools/Ancient Dungeon/...  Re-running any step is safe (it rebuilds, never duplicates).
    /// </summary>
    public static class AncientDungeonBuilder
    {
        public const string Root = "Assets/Art/AncientDungeon";
        const string SrcPng = Root + "/ancient_dungeon_tileset.png";      // 16px source art (kept untouched)
        public const string Png = Root + "/ancient_dungeon_tileset_32.png";     // Scale2x result used in game
        public const string Tsx = Root + "/ancient_dungeon_tileset.tsx";
        const string Tmx = Root + "/ancient_dungeon_map.tmx";
        const string FxPng = Root + "/ancient_dungeon_fx.png";
        const string TilesDir = Root + "/Tiles";
        const string AnimTilesDir = Root + "/Tiles/Animated";
        public const string AnimDir = Root + "/Animations";
        public const string ScenePath = "Assets/Scenes/AncientDungeon.unity";
        const string PlayerSpritePath = "Assets/Undead Survivor/Sprites/Farmer 0.png";
        const int T = 16;        // map tile size in the Tiled file (1 tile = 1 Unity unit)
        const int Up = 2;        // Scale2x factor
        public const int TS = T * Up;   // in-game sprite size and Pixels Per Unit (32)

        // ------------------------------------------------------------------ data tables

        /// <summary>Multi-tile objects: base → (rows, cols).</summary>
        static readonly Dictionary<string, (int rows, int cols)> Multi = new()
        {
            ["golem"] = (3, 2), ["big_pillar"] = (3, 2), ["pillar_d"] = (2, 1), ["pillar_c"] = (2, 1),
            ["boulder"] = (2, 2), ["stall"] = (3, 3), ["shelf_potion"] = (2, 1), ["shelf_weapons"] = (2, 1),
            ["bookshelf"] = (2, 1), ["bookshelf_broken"] = (2, 1), ["armor"] = (2, 1), ["pedestal"] = (2, 1),
            ["torch_stand"] = (2, 1), ["fallen_d"] = (1, 2), ["fallen_c"] = (1, 2), ["chandelier"] = (1, 2),
            ["table"] = (1, 2), ["gate_open"] = (3, 1), ["gate_closed"] = (3, 1), ["boss_gate_open"] = (3, 1),
            ["boss_gate_closed"] = (3, 1), ["window"] = (2, 1), ["tapestry"] = (2, 1), ["boss_arch"] = (2, 1),
            ["fireplace"] = (2, 2), ["relief"] = (2, 4), ["rug"] = (2, 3), ["rune"] = (3, 3),
            ["spawn_pillar"] = (3, 3), ["rune_big"] = (9, 9), ["golem_back"] = (3, 2),
            ["big_pillar_xl"] = (4, 3), ["big_pillar_broken"] = (2, 3), ["big_pillar_fallen"] = (2, 4),
        };

        /// <summary>What each prop does to movement / bullets. Anything not listed is Walkable.</summary>
        static readonly Dictionary<string, PropCategory> Category = new()
        {
            // Cover: blocks walking + bullets
            ["golem"] = PropCategory.Cover, ["big_pillar"] = PropCategory.Cover, ["pillar_d"] = PropCategory.Cover,
            ["pillar_c"] = PropCategory.Cover, ["boulder"] = PropCategory.Cover, ["fallen_d"] = PropCategory.Cover,
            ["fallen_c"] = PropCategory.Cover, ["stall"] = PropCategory.Cover, ["shelf_potion"] = PropCategory.Cover,
            ["shelf_weapons"] = PropCategory.Cover, ["bookshelf"] = PropCategory.Cover,
            ["bookshelf_broken"] = PropCategory.Cover, ["armor"] = PropCategory.Cover,
            ["torch_stand"] = PropCategory.Cover, ["pedestal"] = PropCategory.Cover, ["block"] = PropCategory.Cover,
            ["block_moss"] = PropCategory.Cover, ["crate"] = PropCategory.Cover, ["barrel"] = PropCategory.Cover,
            ["barrel_x"] = PropCategory.Cover, ["sack"] = PropCategory.Cover, ["stump_d"] = PropCategory.Cover,
            ["stump_c"] = PropCategory.Cover, ["spawn_pillar"] = PropCategory.Cover, ["golem_back"] = PropCategory.Cover,
            ["big_pillar_xl"] = PropCategory.Cover, ["big_pillar_broken"] = PropCategory.Cover, ["big_pillar_fallen"] = PropCategory.Cover,
            // Obstacle: blocks walking only
            ["rock"] = PropCategory.Obstacle, ["pot"] = PropCategory.Obstacle, ["chest"] = PropCategory.Obstacle,
            ["brazier_lit"] = PropCategory.Obstacle, ["brazier_off"] = PropCategory.Obstacle,
            ["table"] = PropCategory.Obstacle, ["chandelier"] = PropCategory.Obstacle,
            // Hazard
            ["spikes_off"] = PropCategory.Hazard, ["spikes_on"] = PropCategory.Hazard,
        };

        /// <summary>Animated things. Props get an AnimationClip, tilemap tiles get an AnimatedTile.</summary>
        static readonly (string baseName, FxFrameGenerator.Kind kind, int frames, float fps, bool isProp, Color32[] glow)[] Fx =
        {
            ("d_up_torch_lit", FxFrameGenerator.Kind.Fire, 4, 9f, false, null),
            ("c_up_torch_lit", FxFrameGenerator.Kind.Fire, 4, 9f, false, null),
            ("fireplace", FxFrameGenerator.Kind.Fire, 4, 8f, false, null),
            ("torch_stand", FxFrameGenerator.Kind.Fire, 4, 9f, true, null),
            ("brazier_lit", FxFrameGenerator.Kind.Fire, 4, 9f, true, null),
            ("c_up_lantern", FxFrameGenerator.Kind.Glow, 6, 5f, false, FxFrameGenerator.LanternGlow),
            ("golem", FxFrameGenerator.Kind.Glow, 6, 4f, true, FxFrameGenerator.EyeGlow),
            ("relief", FxFrameGenerator.Kind.Glow, 6, 4f, false, FxFrameGenerator.EyeGlow),
            ("rune", FxFrameGenerator.Kind.Glow, 6, 3f, false, FxFrameGenerator.RuneGlow),
            ("portal", FxFrameGenerator.Kind.Portal, 6, 6f, true, null),
            ("spawn_pillar", FxFrameGenerator.Kind.Glow, 6, 4f, true, FxFrameGenerator.RuneGlow),
            ("rune_big", FxFrameGenerator.Kind.Glow, 6, 3f, false, FxFrameGenerator.RuneGlow),
            ("candles", FxFrameGenerator.Kind.Fire, 4, 10f, true, null),
        };

        static readonly Regex MultiRx = new(@"^(.*)_(\d+)_(\d+)$");

        // ------------------------------------------------------------------ menu

        [MenuItem("Tools/Ancient Dungeon/Build Everything", priority = 0)]
        public static void BuildEverything()
        {
            SetupProject();
            SliceTileset();
            GenerateAnimations();
            CreateTileAssets();
            if (!EnsureScene()) return;
            BuildMap();
        }

        [MenuItem("Tools/Ancient Dungeon/1. Setup Layers", priority = 20)]
        public static void SetupProject()
        {
            var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);

            // sorting layers: Default < Floor < Objects < UI
            var sl = tm.FindProperty("m_SortingLayers");
            foreach (var n in new[] { MapLayers.SortFloor, MapLayers.SortObjects, "UI" })
            {
                bool found = false;
                for (int i = 0; i < sl.arraySize; i++)
                    if (sl.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == n) found = true;
                if (found) continue;
                sl.InsertArrayElementAtIndex(sl.arraySize);
                var e = sl.GetArrayElementAtIndex(sl.arraySize - 1);
                e.FindPropertyRelative("name").stringValue = n;
                e.FindPropertyRelative("uniqueID").uintValue = (uint)(n.GetHashCode() & 0x7fffffff);
            }

            // physics layers
            var layers = tm.FindProperty("layers");
            foreach (var n in MapLayers.All)
            {
                bool found = false;
                for (int i = 0; i < 32; i++) if (layers.GetArrayElementAtIndex(i).stringValue == n) found = true;
                if (found) continue;
                for (int i = 8; i < 32; i++)
                {
                    var p = layers.GetArrayElementAtIndex(i);
                    if (!string.IsNullOrEmpty(p.stringValue)) continue;
                    p.stringValue = n;
                    break;
                }
            }
            tm.ApplyModifiedProperties();

            // bullets fly over obstacles / floor props / traps and through each other
            int proj = LayerMask.NameToLayer(MapLayers.Projectile);
            foreach (var n in new[] { MapLayers.Obstacle, MapLayers.Walkable, MapLayers.Hazard, MapLayers.Projectile })
                Physics2D.IgnoreLayerCollision(proj, LayerMask.NameToLayer(n), true);
            AssetDatabase.SaveAssets();
            Debug.Log("[AncientDungeon] Sorting layers + physics layers ready.");
        }

        [MenuItem("Tools/Ancient Dungeon/2. Slice Tileset", priority = 21)]
        public static void SliceTileset()
        {
            var map = TmxMap.Load(Tmx, Tsx);
            UpscaleTileset(map);
            int texH = map.texH * Up;
            var rects = new List<(string, Rect)>();
            foreach (var kv in map.tileName)
            {
                int id = kv.Key - 1;
                rects.Add((kv.Value, new Rect((id % map.columns) * TS, texH - (id / map.columns + 1) * TS, TS, TS)));
            }
            Slice(Png, rects);
            Debug.Log($"[AncientDungeon] Sliced {rects.Count} tileset sprites at {TS}x{TS}.");
        }

        /// <summary>Scale2x every 16px tile of the source sheet into a 32px sheet (tile by tile, no bleeding).</summary>
        static void UpscaleTileset(TmxMap map)
        {
            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            src.LoadImage(File.ReadAllBytes(SrcPng));
            var px = src.GetPixels32();
            int sw = src.width, sh = src.height, dw = sw * Up, dh = sh * Up;
            var dst = new Color32[dw * dh];
            int rows = sh / T, cols = sw / T;
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                var tile = new Color32[T * T];
                for (int y = 0; y < T; y++)
                for (int x = 0; x < T; x++)
                    tile[y * T + x] = px[(sh - 1 - (r * T + y)) * sw + c * T + x];
                var big = FxFrameGenerator.Scale2x(tile, T, T);
                for (int y = 0; y < TS; y++)
                for (int x = 0; x < TS; x++)
                    dst[(dh - 1 - (r * TS + y)) * dw + c * TS + x] = big[y * TS + x];
            }
            var outTex = new Texture2D(dw, dh, TextureFormat.RGBA32, false);
            outTex.SetPixels32(dst);
            outTex.Apply();
            File.WriteAllBytes(Png, outTex.EncodeToPNG());
            AssetDatabase.ImportAsset(Png, ImportAssetOptions.ForceUpdate);
        }

        [MenuItem("Tools/Ancient Dungeon/3. Generate Animations", priority = 22)]
        public static void GenerateAnimations()
        {
            var map = TmxMap.Load(Tmx, Tsx);
            var nameToId = map.tileName.ToDictionary(kv => kv.Value, kv => kv.Key - 1);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(File.ReadAllBytes(SrcPng)); // frames are made at 16px, then Scale2x'd when packed
            var px = tex.GetPixels32();
            int texW = tex.width, texH = tex.height;

            Color32[] ReadTile(int id)
            {
                var a = new Color32[T * T];
                int ox = (id % map.columns) * T, oyTop = (id / map.columns) * T;
                for (int y = 0; y < T; y++)
                for (int x = 0; x < T; x++)
                    a[y * T + x] = px[(texH - 1 - (oyTop + y)) * texW + ox + x];
                return a;
            }

            // per animated tile name → its frames
            var cells = new List<(string name, Color32[] pix)>();
            var tileFrames = new Dictionary<string, List<string>>();
            var groupInfo = new List<(string baseName, float fps, bool isProp, List<(string tile, int r, int c)> tiles)>();

            int seed = 1;
            foreach (var fx in Fx)
            {
                var (rows, cols) = Multi.TryGetValue(fx.baseName, out var rc) ? rc : (1, 1);
                int w = cols * T, h = rows * T;
                var comp = new Color32[w * h];
                for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    string tn = rows * cols == 1 && !Multi.ContainsKey(fx.baseName) ? fx.baseName : $"{fx.baseName}_{r}_{c}";
                    var tile = ReadTile(nameToId[tn]);
                    for (int y = 0; y < T; y++)
                    for (int x = 0; x < T; x++)
                        comp[(r * T + y) * w + c * T + x] = tile[y * T + x];
                }

                var frames = FxFrameGenerator.Make(fx.kind, comp, w, h, fx.frames, seed++ * 7919, fx.glow);
                var used = new List<(string, int, int)>();
                for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    string tn = rows * cols == 1 && !Multi.ContainsKey(fx.baseName) ? fx.baseName : $"{fx.baseName}_{r}_{c}";
                    var sub = frames.Select(f => Cut(f, w, c * T, r * T)).ToList();
                    if (sub.Skip(1).All(s => FxFrameGenerator.Same(s, sub[0]))) continue; // this cell never changes
                    var names = new List<string>();
                    for (int k = 0; k < sub.Count; k++)
                    {
                        string fn = $"{tn}@{k}";
                        cells.Add((fn, sub[k]));
                        names.Add(fn);
                    }
                    tileFrames[tn] = names;
                    used.Add((tn, r, c));
                }
                groupInfo.Add((fx.baseName, fx.fps, fx.isProp, used));
            }

            // pack frames into one sheet, 32 cells per row
            const int perRow = 32;
            int sheetW = perRow * TS, sheetRows = Mathf.CeilToInt(cells.Count / (float)perRow), sheetH = sheetRows * TS;
            var sheet = new Texture2D(sheetW, sheetH, TextureFormat.RGBA32, false);
            sheet.SetPixels32(new Color32[sheetW * sheetH]);
            var rects = new List<(string, Rect)>();
            for (int i = 0; i < cells.Count; i++)
            {
                int cx = (i % perRow) * TS, cyTop = (i / perRow) * TS;
                var big = FxFrameGenerator.Scale2x(cells[i].pix, T, T);
                for (int y = 0; y < TS; y++)
                for (int x = 0; x < TS; x++)
                    sheet.SetPixel(cx + x, sheetH - 1 - (cyTop + y), big[y * TS + x]);
                rects.Add((cells[i].name, new Rect(cx, sheetH - cyTop - TS, TS, TS)));
            }
            sheet.Apply();
            File.WriteAllBytes(FxPng, sheet.EncodeToPNG());
            AssetDatabase.ImportAsset(FxPng, ImportAssetOptions.ForceUpdate);
            Slice(FxPng, rects);

            var fxSprites = AssetDatabase.LoadAllAssetsAtPath(FxPng).OfType<Sprite>().ToDictionary(s => s.name);
            EnsureFolder(AnimTilesDir);
            EnsureFolder(AnimDir);

            foreach (var g in groupInfo)
            {
                if (g.isProp)
                {
                    // one looping clip that swaps sprites on the prop's child renderers ("r{row}c{col}")
                    var clip = new AnimationClip { frameRate = g.fps, name = g.baseName };
                    foreach (var (tile, r, c) in g.tiles)
                    {
                        var fr = tileFrames[tile];
                        var keys = new ObjectReferenceKeyframe[fr.Count + 1];
                        for (int k = 0; k <= fr.Count; k++)
                            keys[k] = new ObjectReferenceKeyframe
                                { time = k / g.fps, value = fxSprites[fr[Mathf.Min(k, fr.Count - 1)]] };
                        AnimationUtility.SetObjectReferenceCurve(clip,
                            EditorCurveBinding.PPtrCurve($"r{r}c{c}", typeof(SpriteRenderer), "m_Sprite"), keys);
                    }
                    var st = AnimationUtility.GetAnimationClipSettings(clip);
                    st.loopTime = true;
                    AnimationUtility.SetAnimationClipSettings(clip, st);

                    string clipPath = $"{AnimDir}/{g.baseName}_loop.anim";
                    string ctrlPath = $"{AnimDir}/{g.baseName}_loop.controller";
                    AssetDatabase.DeleteAsset(clipPath);
                    AssetDatabase.DeleteAsset(ctrlPath);
                    AssetDatabase.CreateAsset(clip, clipPath);
                    AnimatorController.CreateAnimatorControllerAtPathWithClip(ctrlPath, clip);
                }
                else
                {
                    bool synced = g.tiles.Count > 1; // multi-tile pictures must stay in sync
                    foreach (var (tile, _, _) in g.tiles)
                    {
                        string p = $"{AnimTilesDir}/{tile}.asset";
                        var at = AssetDatabase.LoadAssetAtPath<AnimatedTile>(p);
                        if (!at)
                        {
                            at = ScriptableObject.CreateInstance<AnimatedTile>();
                            AssetDatabase.CreateAsset(at, p);
                        }
                        at.m_AnimatedSprites = tileFrames[tile].Select(n => fxSprites[n]).ToArray();
                        at.m_MinSpeed = synced ? g.fps : g.fps * 0.85f;
                        at.m_MaxSpeed = synced ? g.fps : g.fps * 1.15f;
                        at.m_TileColliderType = map.Flag(nameToId[tile] + 1, "solid") ? Tile.ColliderType.Grid : Tile.ColliderType.None;
                        EditorUtility.SetDirty(at);
                    }
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[AncientDungeon] Generated {cells.Count} animation frames for {groupInfo.Count} looping effects.");
        }

        [MenuItem("Tools/Ancient Dungeon/4. Create Tile Assets", priority = 23)]
        public static void CreateTileAssets()
        {
            var map = TmxMap.Load(Tmx, Tsx);
            var sprites = AssetDatabase.LoadAllAssetsAtPath(Png).OfType<Sprite>().ToDictionary(s => s.name);
            EnsureFolder(TilesDir);
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var kv in map.tileName)
                {
                    string p = $"{TilesDir}/{kv.Value}.asset";
                    var tile = AssetDatabase.LoadAssetAtPath<Tile>(p);
                    if (!tile)
                    {
                        tile = ScriptableObject.CreateInstance<Tile>();
                        AssetDatabase.CreateAsset(tile, p);
                    }
                    tile.sprite = sprites[kv.Value];
                    tile.colliderType = map.Flag(kv.Key, "solid") ? Tile.ColliderType.Grid : Tile.ColliderType.None;
                    EditorUtility.SetDirty(tile);
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Opens (or creates) the AncientDungeon scene. Returns false if the user cancelled.</summary>
        public static bool EnsureScene() => EnsureScene(ScenePath);

        /// <summary>Opens (or creates) the scene at <paramref name="scenePath"/>. Returns false if the user cancelled.</summary>
        public static bool EnsureScene(string scenePath)
        {
            var active = EditorSceneManager.GetActiveScene();
            if (active.path == scenePath) return true;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
            if (File.Exists(scenePath)) EditorSceneManager.OpenScene(scenePath);
            else
            {
                var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(s, scenePath);
            }
            return true;
        }

        // ------------------------------------------------------------------ build map

        [MenuItem("Tools/Ancient Dungeon/5. Build Map (active scene)", priority = 24)]
        public static void BuildMap() => BuildMap(Tmx, "AncientDungeon");

        /// <summary>
        /// Builds any map made with the Ancient Dungeon tileset into the active scene under a root object
        /// called <paramref name="rootName"/> (rebuilt, never duplicated). Used by the Puzzle Dungeon too.
        /// </summary>
        public static GameObject BuildMap(string tmxPath, string rootName)
        {
            var map = TmxMap.Load(tmxPath, Tsx);
            foreach (var g in new[] { "Spawns", "Doors", "Lights", "Rooms" })
                if (!map.groups.ContainsKey(g)) map.groups[g] = new List<TmxObject>();
            var sprites = AssetDatabase.LoadAllAssetsAtPath(Png).OfType<Sprite>().ToDictionary(s => s.name);
            int H = map.H;

            var old = GameObject.Find(rootName);
            if (old) Object.DestroyImmediate(old);
            var root = new GameObject(rootName);

            // --- tilemaps (the "map" itself)
            var gridGo = Child(root, "Grid");
            gridGo.AddComponent<Grid>().cellSize = Vector3.one;
            var ground = MakeTilemap(gridGo, "Ground", 0);
            var shadows = MakeTilemap(gridGo, "Shadows", 1);
            var walls = MakeTilemap(gridGo, "Walls", 2);
            walls.gameObject.layer = LayerMask.NameToLayer(MapLayers.Wall);
            var rb = walls.gameObject.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Static;
            var tc = walls.gameObject.AddComponent<TilemapCollider2D>();
            tc.compositeOperation = Collider2D.CompositeOperation.Merge;
            var comp = walls.gameObject.AddComponent<CompositeCollider2D>();
            comp.geometryType = CompositeCollider2D.GeometryType.Polygons;

            FillTilemap(map, "Ground", ground);
            FillTilemap(map, "Shadows", shadows);
            FillTilemap(map, "Walls", walls);
            // Large maps can make the merged collider come out empty (no walls at all). Check, and fall back to
            // one box per wall tile, which always works.
            tc.ProcessTilemapChanges();
            comp.GenerateGeometry();
            if (comp.pathCount == 0)
            {
                Object.DestroyImmediate(comp);
                tc.compositeOperation = Collider2D.CompositeOperation.None;
                tc.ProcessTilemapChanges();
                Debug.Log($"[AncientDungeonBuilder] merged wall collider was empty: using {tc.shapeCount} tile boxes instead.");
            }

            // --- props (every object on the map, sorted by what it does to the player)
            var propsRoot = Child(root, "Props");
            var catRoots = new Dictionary<PropCategory, GameObject>();
            foreach (PropCategory c in System.Enum.GetValues(typeof(PropCategory)))
                catRoots[c] = Child(propsRoot, c.ToString());

            var groups = new Dictionary<(string b, int ox, int oy), List<(int r, int c, int gid)>>();
            foreach (var layerName in new[] { "Decor", "Overhead" })
            {
                var a = map.layers[layerName];
                for (int ty = 0; ty < H; ty++)
                for (int tx = 0; tx < map.W; tx++)
                {
                    int gid = a[tx, ty];
                    if (gid == 0) continue;
                    string n = map.Name(gid);
                    if (n.StartsWith("gate_") || n.StartsWith("boss_gate_")) continue; // built from Doors layer
                    var m = MultiRx.Match(n);
                    if (m.Success && Multi.ContainsKey(m.Groups[1].Value))
                    {
                        int r = int.Parse(m.Groups[2].Value), c = int.Parse(m.Groups[3].Value);
                        Add(groups, (m.Groups[1].Value, tx - c, ty - r), (r, c, gid));
                    }
                    else Add(groups, (n, tx, ty), (0, 0, gid));
                }
            }

            var spawnObjs = map.groups["Spawns"];
            var revealAfterBoss = new List<GameObject>();
            var animControllers = new Dictionary<string, RuntimeAnimatorController>();
            int propCount = 0;

            foreach (var kv in groups)
            {
                var (b, ox, oy) = kv.Key;
                var (rows, cols) = Multi.TryGetValue(b, out var rc) ? rc : (1, 1);
                var cat = Category.TryGetValue(b, out var cc) ? cc : PropCategory.Walkable;
                var go = new GameObject(b);
                go.transform.SetParent(catRoots[cat].transform, false);
                go.transform.position = new Vector3(ox + cols / 2f, H - (oy + rows), 0);
                go.layer = LayerMask.NameToLayer(MapLayers.LayerFor(cat));
                bool flat = cat == PropCategory.Walkable || cat == PropCategory.Hazard;

                bool solidFoot = false, destructible = false, explosive = false;
                // footprint = contiguous solid rows counted up from the bottom (stall and toppled pillar have 2)
                var solidRows = new HashSet<int>(kv.Value.Where(v => map.Flag(v.gid, "solid")).Select(v => v.r));
                int footRows = 0;
                for (int rr = rows - 1; rr >= 0 && solidRows.Contains(rr); rr--) footRows++;
                footRows = Mathf.Max(1, footRows);
                SpriteRenderer firstSr = null;
                foreach (var (r, c, gid) in kv.Value)
                {
                    string n = map.Name(gid);
                    var cell = new GameObject($"r{r}c{c}");
                    cell.layer = go.layer;
                    cell.transform.SetParent(go.transform, false);
                    cell.transform.localPosition = new Vector3(c + 0.5f - cols / 2f, rows - r - 0.5f, 0);
                    var sr = cell.AddComponent<SpriteRenderer>();
                    sr.sprite = sprites[n];
                    sr.sortingLayerName = flat ? MapLayers.SortFloor : MapLayers.SortObjects;
                    sr.sortingOrder = flat ? 3 : 0;
                    firstSr ??= sr;
                    if (r >= rows - footRows && map.Flag(gid, "solid")) solidFoot = true;
                    destructible |= map.Flag(gid, "destructible");
                    explosive |= map.Flag(gid, "explosive");
                }

                if (!flat) go.AddComponent<SortingGroup>().sortingLayerName = MapLayers.SortObjects;

                if ((cat == PropCategory.Cover || cat == PropCategory.Obstacle) && solidFoot)
                {
                    var box = go.AddComponent<BoxCollider2D>();
                    box.size = new Vector2(cols - 0.125f, footRows - 0.125f);
                    box.offset = new Vector2(0, box.size.y / 2f);
                }

                if (cat == PropCategory.Hazard)
                {
                    var box = go.AddComponent<BoxCollider2D>();
                    box.isTrigger = true;
                    box.size = new Vector2(0.8f, 0.8f);
                    box.offset = new Vector2(0, 0.5f);
                    var trap = go.AddComponent<SpikeTrap>();
                    trap.spriteRenderer = firstSr;
                    trap.offSprite = sprites["spikes_off"];
                    trap.onSprite = sprites["spikes_on"];
                    trap.phase = ((ox + oy) % 2) * 1.2f; // checkerboard rhythm
                }

                if (destructible)
                {
                    var d = go.AddComponent<Destructible>();
                    d.explosive = explosive;
                    d.hp = explosive ? 1 : 3;
                }

                var mp = go.AddComponent<MapProp>();
                mp.baseName = b; mp.category = cat; mp.destructible = destructible; mp.explosive = explosive;

                // looping animation (torch stands, braziers, golem eyes, portal)
                string ctrlPath = $"{AnimDir}/{b}_loop.controller";
                if (!animControllers.TryGetValue(b, out var ctrl))
                    animControllers[b] = ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ctrlPath);
                if (ctrl)
                {
                    go.AddComponent<Animator>().runtimeAnimatorController = ctrl;
                    go.AddComponent<AnimatorRandomStart>();
                }

                // portal & chest only appear after the boss dies
                if (b == "portal" || b == "chest")
                {
                    var center = new Vector2(ox + 0.5f, H - oy - 0.5f);
                    if (spawnObjs.Any(s => s.type == b && s.P("appears") == "after_boss" &&
                                           Vector2.Distance(map.World(s.x, s.y), center) < 1.5f))
                    {
                        revealAfterBoss.Add(go);
                        go.SetActive(false);
                    }
                }
                propCount++;
            }

            // --- doors
            var doorsRoot = Child(root, "Doors");
            var doors = new List<DoorController>();
            foreach (var o in map.groups["Doors"])
            {
                bool boss = o.B("boss");
                string kind = boss ? "boss_gate" : "gate";
                float left = o.x / T, top = H - o.y / T;
                int n = Mathf.Max(3, Mathf.RoundToInt(o.h / T)); // gate height in tiles (corridor width)
                var go = Child(doorsRoot, $"{o.name}_c{o.I("corridor")}_{o.P("side")}");
                go.layer = LayerMask.NameToLayer(MapLayers.Door);
                go.transform.position = new Vector3(left + 0.5f, top - n, 0);
                go.AddComponent<SortingGroup>().sortingLayerName = MapLayers.SortObjects;
                var dc = go.AddComponent<DoorController>();
                dc.roomId = o.I("room"); dc.corridorId = o.I("corridor"); dc.isBoss = boss; dc.side = o.P("side");
                dc.cells = new SpriteRenderer[n];
                dc.openSprites = new Sprite[n];
                dc.closedSprites = new Sprite[n];
                for (int k = 0; k < n; k++)
                {
                    // source row of the 3-tile gate art: top / repeated middle / bottom.
                    // The boss gate keeps a single golem eye in the centre, other cells use the grille.
                    int row = k == 0 ? 0 : boss ? (k == n / 2 ? 1 : 2) : (k == n - 1 ? 2 : 1);
                    var cell = Child(go, $"r{k}c0");
                    cell.transform.localPosition = new Vector3(0, n - 0.5f - k, 0);
                    var sr = cell.AddComponent<SpriteRenderer>();
                    sr.sortingLayerName = MapLayers.SortObjects;
                    dc.cells[k] = sr;
                    dc.openSprites[k] = sprites[$"{kind}_open_{row}_0"];
                    dc.closedSprites[k] = sprites[$"{kind}_closed_{row}_0"];
                }
                var box = go.AddComponent<BoxCollider2D>();
                box.size = new Vector2(1, n);
                box.offset = new Vector2(0, n / 2f);
                dc.blocker = box;
                dc.SetInitial(boss); // boss gate starts closed
                doors.Add(dc);
            }

            // --- spawns
            var spawnsRoot = Child(root, "Spawns");
            var spawnTf = new List<(TmxObject o, Transform t)>();
            int idx = 0;
            foreach (var o in spawnObjs)
            {
                var go = Child(spawnsRoot, $"{o.name}_r{o.I("room")}_{idx++}");
                go.transform.position = map.World(o.x, o.y);
                spawnTf.Add((o, go.transform));
            }
            Transform SpawnOf(string type, int room) => spawnTf.FirstOrDefault(s => s.o.type == type && s.o.I("room") == room).t;

            // --- portal & chest that only exist as spawn points: build them hidden, revealed after the boss
            foreach (var (o, tf) in spawnTf.Where(s => s.o.P("appears") == "after_boss"))
            {
                string b = o.type; // "portal" | "chest"
                if (!sprites.ContainsKey(b) || revealAfterBoss.Any(g => g.name == b)) continue;
                var cat = b == "chest" ? PropCategory.Obstacle : PropCategory.Walkable;
                var go = new GameObject(b);
                go.transform.SetParent(catRoots[cat].transform, false);
                go.transform.position = tf.position - new Vector3(0, 0.5f, 0); // pivot = bottom of the cell
                go.layer = LayerMask.NameToLayer(MapLayers.LayerFor(cat));
                var cell = Child(go, "r0c0");
                cell.layer = go.layer;
                cell.transform.localPosition = new Vector3(0, 0.5f, 0);
                var sr = cell.AddComponent<SpriteRenderer>();
                sr.sprite = sprites[b];
                go.AddComponent<SortingGroup>().sortingLayerName = MapLayers.SortObjects;
                var box = go.AddComponent<BoxCollider2D>();
                box.size = new Vector2(0.875f, 0.875f);
                box.offset = new Vector2(0, 0.45f);
                box.isTrigger = b == "portal"; // walk into the portal, bump into the chest
                var mp = go.AddComponent<MapProp>();
                mp.baseName = b; mp.category = cat;
                var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>($"{AnimDir}/{b}_loop.controller");
                if (ctrl)
                {
                    go.AddComponent<Animator>().runtimeAnimatorController = ctrl;
                    go.AddComponent<AnimatorRandomStart>();
                }
                go.SetActive(false);
                revealAfterBoss.Add(go);
            }

            // --- lights
            var lightsRoot = Child(root, "Lights");
            var globalGo = Child(lightsRoot, "Global Light 2D");
            var global = globalGo.AddComponent<Light2D>();
            global.lightType = Light2D.LightType.Global;
            global.intensity = 0.74f;
            global.color = new Color(1.0f, 0.86f, 0.62f);   // Maya theme: warm golden ambient (was cool blue)
            ApplyToAllSortingLayers(global);
            globalGo.AddComponent<AmbientController>();

            var golemEyes = new List<FlickerLight2D>();
            foreach (var o in map.groups["Lights"])
            {
                var go = Child(lightsRoot, o.name);
                go.transform.position = map.World(o.x, o.y);
                var l = go.AddComponent<Light2D>();
                l.lightType = Light2D.LightType.Point;
                l.pointLightOuterRadius = o.I("radius") / (float)T;
                l.pointLightInnerRadius = 0f;      // soft pool, no flat bright core
                l.falloffIntensity = 0.75f;        // fades faster → warm pools, dim room centres
                l.intensity = o.F("intensity", 1f) * 0.85f;
                l.color = TmxMap.ParseColor(o.P("color"));
                ApplyToAllSortingLayers(l);

                var fl = go.AddComponent<FlickerLight2D>();
                switch (o.name)
                {
                    case "golem_eye":
                    case "rune":
                    case "spawner":
                        fl.mode = FlickerLight2D.Mode.Pulse; fl.intensityAmount = 0.2f; fl.radiusAmount = 0.03f;
                        fl.wobble = 0f; fl.speed = 0.35f;
                        if (o.name == "golem_eye") golemEyes.Add(fl);
                        break;
                    case "moonlight":
                        fl.mode = FlickerLight2D.Mode.Shimmer; fl.intensityAmount = 0.1f; fl.radiusAmount = 0.02f;
                        fl.wobble = 0f; fl.speed = 0.5f;
                        break;
                    case "candle":
                        fl.mode = FlickerLight2D.Mode.Flame; fl.intensityAmount = 0.18f; fl.radiusAmount = 0.06f;
                        fl.wobble = 0.02f; fl.speed = 4f;
                        break;
                    case "lantern":
                        fl.mode = FlickerLight2D.Mode.Flame; fl.intensityAmount = 0.06f; fl.radiusAmount = 0.02f;
                        fl.wobble = 0.015f; fl.speed = 1.5f;
                        break;
                    default: // torch, torch_stand, brazier, fireplace
                        fl.mode = FlickerLight2D.Mode.Flame; fl.intensityAmount = o.B("flicker") ? 0.12f : 0.05f;
                        fl.radiusAmount = 0.04f; fl.wobble = 0.04f; fl.speed = 3f;
                        break;
                }
            }

            // --- rooms
            var roomsRoot = Child(root, "Rooms");
            foreach (var o in map.groups["Rooms"].Where(r => r.type == "room"))
            {
                int id = o.I("room");
                var go = Child(roomsRoot, o.name);
                go.layer = LayerMask.NameToLayer(MapLayers.Walkable);
                float x0 = o.x / T, yTop = H - o.y / T, w = o.w / T, h = o.h / T;
                go.transform.position = new Vector3(x0 + w / 2f, yTop - h / 2f, 0);
                var box = go.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = new Vector2(w - 2f, h - 2f); // 1 tile inset: trigger only once past the gate
                var rcmp = go.AddComponent<RoomController>();
                rcmp.roomId = id; rcmp.kind = o.P("kind"); rcmp.tier = o.P("tier");
                rcmp.enemyCount = o.I("enemies"); rcmp.ambient = o.F("ambient", 0.7f);
                rcmp.doors = doors.Where(d => d.roomId == id).ToArray();
                rcmp.enemySpawns = spawnTf.Where(s => s.o.type == "enemy_spawn" && s.o.I("room") == id).Select(s => s.t).ToArray();
                rcmp.bossSpawn = SpawnOf("boss_spawn", id);
                rcmp.spawner = SpawnOf("enemy_spawner", id);
                if (rcmp.spawner)
                    rcmp.spawnerLight = lightsRoot.GetComponentsInChildren<Light2D>()
                        .Where(l => l.name == "spawner")
                        .OrderBy(l => Vector2.Distance(l.transform.position, rcmp.spawner.position))
                        .FirstOrDefault();
                rcmp.traderPoint = SpawnOf("trader", id);
                rcmp.shopItemPoints = spawnTf.Where(s => s.o.type == "shop_item" && s.o.I("room") == id)
                    .OrderBy(s => s.o.I("slot")).Select(s => s.t).ToArray();
                if (rcmp.kind == "boss") rcmp.revealAfterBoss = revealAfterBoss.ToArray();
            }

            // --- golem vestibule: opens the boss gate. Read from the map ("vestibule" object);
            //     old maps without it fall back to Tiled cells x 99..105, y 11..19.
            var vo = map.groups["Rooms"].FirstOrDefault(r => r.type == "vestibule");
            if (vo != null || tmxPath == Tmx) BuildVestibule(map, vo, roomsRoot, doors, golemEyes);

            // --- player + camera
            var startT = SpawnOf("player_start", 1);
            var player = EnsurePlayer(startT ? startT.position : Vector3.zero);
            EnsureCamera(player);

            EditorSceneManager.MarkSceneDirty(root.scene);
            EditorSceneManager.SaveScene(root.scene);
            Debug.Log($"[{rootName}] Built map: {propCount} props, {doors.Count} doors, " +
                      $"{map.groups["Lights"].Count} lights, {map.groups["Rooms"].Count} rooms.");
            return root;
        }

        static void BuildVestibule(TmxMap map, TmxObject vo, GameObject roomsRoot, List<DoorController> doors, List<FlickerLight2D> golemEyes)
        {
            int H = map.H;
            float vx = vo != null ? vo.x / T : 99, vy = vo != null ? vo.y / T : 11;
            float vw = vo != null ? vo.w / T : 7, vh = vo != null ? vo.h / T : 9;
            var vest = Child(roomsRoot, "BossVestibule");
            vest.layer = LayerMask.NameToLayer(MapLayers.Walkable);
            vest.transform.position = new Vector3(vx + vw / 2f, H - vy - vh / 2f, 0);
            var vb = vest.AddComponent<BoxCollider2D>();
            vb.isTrigger = true;
            vb.size = new Vector2(vw, vh);
            var vt = vest.AddComponent<BossVestibuleTrigger>();
            vt.bossGate = doors.FirstOrDefault(d => d.isBoss);
            vt.golemEyes = golemEyes.ToArray();
        }

        // ------------------------------------------------------------------ helpers


        static GameObject EnsurePlayer(Vector3 pos)
        {
            var existing = GameObject.FindGameObjectWithTag("Player");
            if (existing) { existing.transform.position = pos; return existing; }

            var go = new GameObject("Player (test)") { tag = "Player" };
            go.layer = LayerMask.NameToLayer(MapLayers.Player);
            go.transform.position = pos;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0; rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var col = go.AddComponent<CircleCollider2D>();
            col.radius = 0.3f; col.offset = new Vector2(0, 0.3f);
            go.AddComponent<SortingGroup>().sortingLayerName = MapLayers.SortObjects;

            var body = new GameObject("Body");
            body.transform.SetParent(go.transform, false);
            var sr = body.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = MapLayers.SortObjects;
            sr.sprite = AssetDatabase.LoadAllAssetsAtPath(PlayerSpritePath).OfType<Sprite>().OrderBy(s => s.name).FirstOrDefault();
            if (sr.sprite) body.transform.localPosition = new Vector3(0, -sr.sprite.bounds.min.y, 0); // feet on the pivot

            var p = go.AddComponent<TopDownPlayer>();
            p.body = sr;
            return go;
        }

        static void EnsureCamera(GameObject player)
        {
            var cam = Camera.main;
            if (!cam)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
                go.AddComponent<UniversalAdditionalCameraData>();
            }
            cam.orthographic = true;
            cam.orthographicSize = 6.75f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.035f, 0.02f);
            cam.transform.position = new Vector3(player.transform.position.x, player.transform.position.y, -10);

            var ppc = cam.GetComponent<PixelPerfectCamera>();
            if (!ppc) ppc = cam.gameObject.AddComponent<PixelPerfectCamera>();
            ppc.assetsPPU = TS; ppc.refResolutionX = 24 * TS; ppc.refResolutionY = Mathf.RoundToInt(13.5f * TS); // same 24x13.5-tile view
            var so = new SerializedObject(ppc);
            var gs = so.FindProperty("m_GridSnapping");
            if (gs != null) { gs.intValue = 2; so.ApplyModifiedProperties(); } // Upscale Render Texture

            var follow = cam.GetComponent<CameraFollow2D>();
            if (!follow) follow = cam.gameObject.AddComponent<CameraFollow2D>();
            follow.target = player.transform;
        }

        public static void ApplyToAllSortingLayers(Light2D l)
        {
            var so = new SerializedObject(l);
            var arr = so.FindProperty("m_ApplyToSortingLayers");
            var layers = SortingLayer.layers;
            arr.arraySize = layers.Length;
            for (int i = 0; i < layers.Length; i++) arr.GetArrayElementAtIndex(i).intValue = layers[i].id;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Tilemap MakeTilemap(GameObject grid, string name, int order)
        {
            var go = Child(grid, name);
            var tm = go.AddComponent<Tilemap>();
            var r = go.AddComponent<TilemapRenderer>();
            r.sortingLayerName = MapLayers.SortFloor;
            r.sortingOrder = order;
            return tm;
        }

        static void FillTilemap(TmxMap map, string layer, Tilemap tm)
        {
            var a = map.layers[layer];
            var cache = new Dictionary<int, TileBase>();
            var pos = new List<Vector3Int>();
            var tiles = new List<TileBase>();
            for (int ty = 0; ty < map.H; ty++)
            for (int tx = 0; tx < map.W; tx++)
            {
                int gid = a[tx, ty];
                if (gid == 0) continue;
                if (!cache.TryGetValue(gid, out var t))
                {
                    string n = map.Name(gid);
                    t = AssetDatabase.LoadAssetAtPath<AnimatedTile>($"{AnimTilesDir}/{n}.asset");
                    if (!t) t = AssetDatabase.LoadAssetAtPath<Tile>($"{TilesDir}/{n}.asset");
                    cache[gid] = t;
                }
                pos.Add(map.Cell(tx, ty));
                tiles.Add(t);
            }
            tm.SetTiles(pos.ToArray(), tiles.ToArray());
        }

        public static void Slice(string pngPath, List<(string name, Rect rect)> rects, SpriteAlignment align = SpriteAlignment.Center)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(pngPath);
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Multiple;
            ti.spritePixelsPerUnit = TS;
            ti.filterMode = FilterMode.Point;
            ti.mipmapEnabled = false;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.alphaIsTransparency = true;
            ti.SaveAndReimport();

            var f = new SpriteDataProviderFactories();
            f.Init();
            var dp = f.GetSpriteEditorDataProviderFromObject(ti);
            dp.InitSpriteEditorDataProvider();

            // keep existing sprite IDs so references survive a re-slice
            var oldIds = dp.GetSpriteRects().ToDictionary(r => r.name, r => r.spriteID);
            var srs = rects.Select(r => new SpriteRect
            {
                name = r.name,
                rect = r.rect,
                alignment = align,
                pivot = align == SpriteAlignment.BottomCenter ? new Vector2(0.5f, 0f) : new Vector2(0.5f, 0.5f),
                spriteID = oldIds.TryGetValue(r.name, out var id) ? id : GUID.Generate(),
            }).ToArray();
            dp.SetSpriteRects(srs);
            var ids = dp.GetDataProvider<ISpriteNameFileIdDataProvider>();
            ids?.SetNameFileIdPairs(srs.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            dp.Apply();
            ti.SaveAndReimport();
        }

        static Color32[] Cut(Color32[] img, int w, int x0, int y0)
        {
            var a = new Color32[T * T];
            for (int y = 0; y < T; y++)
            for (int x = 0; x < T; x++)
                a[y * T + x] = img[(y0 + y) * w + x0 + x];
            return a;
        }

        public static GameObject Child(GameObject parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            return go;
        }

        static void Add<TK, TV>(Dictionary<TK, List<TV>> d, TK k, TV v)
        {
            if (!d.TryGetValue(k, out var l)) d[k] = l = new List<TV>();
            l.Add(v);
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
