using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AncientDungeon.Puzzle;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AncientDungeon.EditorTools
{
    /// <summary>
    /// Builds the Puzzle Dungeon scene from Tools/PuzzleDungeonGenerator output:
    /// the map itself through <see cref="AncientDungeonBuilder.BuildMap(string,string)"/>, then every puzzle
    /// object from the "Puzzles" object layer, wired together by signal id.
    /// Menu: Tools/Puzzle Dungeon/Build Puzzle Map. Re-running rebuilds, never duplicates.
    /// </summary>
    public static class PuzzleDungeonBuilder
    {
        const string Root = "Assets/Art/PuzzleDungeon";
        public const string Tmx = Root + "/puzzle_dungeon_map.tmx";
        const string SheetPng = Root + "/puzzle_props.png";
        const string SheetJson = Root + "/puzzle_props.json";
        public const string ScenePath = "Assets/Scenes/PuzzleDungeon.unity";
        const string RootName = "PuzzleDungeon";
        const string Player2Name = "Player 2";
        const string Player2Sprite = "Assets/Undead Survivor/Sprites/Farmer 1.png";

        static readonly Color[] RuneColors =
            { new(0.89f, 0.29f, 0.27f), new(0.33f, 0.57f, 0.96f), new(0.36f, 0.81f, 0.44f), new(0.96f, 0.80f, 0.33f) };
        static readonly Color[] OrbColors =
            { new(0.25f, 0.78f, 0.75f), new(0.34f, 0.80f, 0.93f), new(0.44f, 0.88f, 0.49f), new(0.98f, 0.67f, 0.28f) };

        [Serializable] class SheetEntry { public string name; public int x, y, w, h; }
        [Serializable] class SheetData { public List<SheetEntry> sprites; }

        [MenuItem("Tools/Puzzle Dungeon/Build Puzzle Map", priority = 0)]
        public static void Build()
        {
            if (!AncientDungeonBuilder.EnsureScene(ScenePath)) return;
            _splitZones.Clear();
            var oldP2 = GameObject.Find(Player2Name);
            if (oldP2) UnityEngine.Object.DestroyImmediate(oldP2);   // so BuildMap finds player 1 by tag
            SliceSheet();
            var root = AncientDungeonBuilder.BuildMap(Tmx, RootName);
            BuildPuzzles(root);
            ApplyYSort(root);
            AddToBuildSettings();
            EditorSceneManager.MarkSceneDirty(root.scene);
            EditorSceneManager.SaveScene(root.scene);
        }

        /// <summary>Entry point for batch mode: Unity -batchmode -executeMethod AncientDungeon.EditorTools.PuzzleDungeonBuilder.BuildBatch -quit</summary>
        public static void BuildBatch()
        {
            AncientDungeonBuilder.SetupProject();
            Build();
        }

        public const string PlayerBuildPath = "Builds/PuzzleDungeon/PuzzleDungeon.exe";

        /// <summary>Windows build of the puzzle map only (it is the first and only scene of this build).</summary>
        [MenuItem("Tools/Puzzle Dungeon/Build Windows Player", priority = 1)]
        public static void BuildWindowsPlayer()
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = PlayerBuildPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            var sum = report.summary;
            Debug.Log($"[PuzzleDungeon] Player build {sum.result}: {sum.outputPath} ({sum.totalSize / (1024 * 1024)} MB, " +
                      $"{sum.totalErrors} errors, {sum.totalWarnings} warnings, {sum.totalTime.TotalSeconds:0}s)");
            if (Application.isBatchMode && sum.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        [MenuItem("Tools/Puzzle Dungeon/Slice Puzzle Sprites", priority = 20)]
        public static void SliceSheet()
        {
            AssetDatabase.ImportAsset(SheetPng, ImportAssetOptions.ForceUpdate);
            var tex = new Texture2D(2, 2);
            tex.LoadImage(File.ReadAllBytes(SheetPng));
            int texH = tex.height;
            UnityEngine.Object.DestroyImmediate(tex);
            var data = JsonUtility.FromJson<SheetData>(File.ReadAllText(SheetJson));
            var rects = data.sprites.Select(e => (e.name, new Rect(e.x, texH - e.y - e.h, e.w, e.h))).ToList();
            AncientDungeonBuilder.Slice(SheetPng, rects, SpriteAlignment.BottomCenter);
            Debug.Log($"[PuzzleDungeon] Sliced {rects.Count} puzzle sprites.");
        }

        // ------------------------------------------------------------------ puzzles

        static void BuildPuzzles(GameObject root)
        {
            var map = TmxMap.Load(Tmx, AncientDungeonBuilder.Tsx);
            var pz = AssetDatabase.LoadAllAssetsAtPath(SheetPng).OfType<Sprite>().ToDictionary(s => s.name);
            var ts = AssetDatabase.LoadAllAssetsAtPath(AncientDungeonBuilder.Png).OfType<Sprite>().ToDictionary(s => s.name);
            var objs = map.groups.TryGetValue("Puzzles", out var l) ? l : new List<TmxObject>();
            int H = map.H;

            var proot = AncientDungeonBuilder.Child(root, "Puzzles");
            var game = AncientDungeonBuilder.Child(root, "PuzzleGame").AddComponent<PuzzleGame>();

            var signals = new Dictionary<string, PuzzleSignal>();
            var plateGroups = new Dictionary<string, List<PuzzleSignal>>();
            var dials = new Dictionary<string, SortedDictionary<int, GlyphDial>>();
            var lamps = new Dictionary<string, SortedDictionary<int, SpriteRenderer>>();
            var boardBraziers = new Dictionary<string, SortedDictionary<int, Brazier>>();
            var boardLevers = new Dictionary<string, SortedDictionary<int, Lever>>();
            var runes = new Dictionary<string, SortedDictionary<int, RuneTile>>();
            var pictures = new List<(ChangingPicture pic, string group)>();
            var displays = new Dictionary<string, SortedDictionary<int, RuneTile>>();
            var crystals = new List<(MemoryCrystal c, string mem)>();
            var doors = new List<(PuzzleDoor d, string req)>();
            var orbs = new List<(OrbPickup o, string src)>();
            var brazierCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AncientDungeonBuilder.AnimDir + "/brazier_lit_loop.controller");

            void Register(PuzzleSignal s, string id)
            {
                if (string.IsNullOrEmpty(id)) return;
                s.id = id;
                if (signals.ContainsKey(id)) Debug.LogError($"[PuzzleDungeon] Duplicate signal id '{id}'.");
                signals[id] = s;
            }
            GameObject Group(string name) => (proot.transform.Find(name) ? proot.transform.Find(name).gameObject : AncientDungeonBuilder.Child(proot, name));

            foreach (var o in objs)
            {
                Vector2 c = map.World(o.x, o.y);                 // point objects sit on a cell centre
                Vector3 bottom = new(c.x, c.y - 0.5f, 0);       // pivot used by everything standing
                switch (o.type)
                {
                    case "crate":
                    {
                        var go = Standing(Group("Crates"), o.name, bottom, ts["crate"], 0.5f, MapLayers.Obstacle);
                        var box = go.AddComponent<BoxCollider2D>();
                        box.size = new Vector2(0.9f, 0.9f); box.offset = new Vector2(0, 0.5f);
                        var rb = go.AddComponent<Rigidbody2D>();
                        rb.bodyType = RigidbodyType2D.Kinematic; rb.interpolation = RigidbodyInterpolation2D.Interpolate;
                        go.AddComponent<PushBlock>().group = o.P("group");
                        break;
                    }
                    case "plate":
                    {
                        var go = Flat(Group("Plates"), o.name, bottom, pz["plate_up"], 3);
                        var p = go.AddComponent<PressurePlate>();
                        p.spriteRenderer = go.GetComponentInChildren<SpriteRenderer>();
                        p.upSprite = pz["plate_up"]; p.downSprite = pz["plate_down"];
                        p.accept = o.P("accept") switch { "blocks" => PressurePlate.Accept.Blocks, "player" => PressurePlate.Accept.Player, _ => PressurePlate.Accept.Both };
                        Register(p, o.P("id"));
                        var g = o.P("group");
                        if (g != "") { if (!plateGroups.TryGetValue(g, out var lst)) plateGroups[g] = lst = new(); lst.Add(p); }
                        break;
                    }
                    case "lever":
                    {
                        var go = Standing(Group("Levers"), o.name, bottom, pz["lever_off"], 0f, MapLayers.Obstacle);
                        SmallCollider(go);
                        var lv = go.AddComponent<Lever>();
                        lv.spriteRenderer = go.GetComponentInChildren<SpriteRenderer>();
                        lv.offSprite = pz["lever_off"]; lv.onSprite = pz["lever_on"];
                        lv.mode = o.P("mode") switch { "oneshot" => Lever.Mode.OneShot, "board" => Lever.Mode.Board, _ => Lever.Mode.Toggle };
                        lv.prompt = "Pull lever";
                        Register(lv, o.P("id"));
                        if (lv.mode == Lever.Mode.Board || o.P("board").StartsWith("pic_")) Add(boardLevers, o.P("board"), o.I("index"), lv);
                        break;
                    }
                    case "reset":
                    {
                        var go = Standing(Group("Levers"), "ResetLever_" + o.P("group"), bottom, pz["reset_off"], 0f, MapLayers.Obstacle);
                        SmallCollider(go);
                        var rl = go.AddComponent<ResetLever>();
                        rl.group = o.P("group"); rl.prompt = "Reset the blocks";
                        rl.spriteRenderer = go.GetComponentInChildren<SpriteRenderer>();
                        rl.offSprite = pz["reset_off"]; rl.onSprite = pz["reset_on"];
                        break;
                    }
                    case "dial":
                    {
                        int start = o.I("start");
                        var go = Standing(Group("Glyphs"), o.name, bottom, pz[$"dial_{start}"], 0f, MapLayers.Obstacle);
                        SmallCollider(go);
                        var d = go.AddComponent<GlyphDial>();
                        d.spriteRenderer = go.GetComponentInChildren<SpriteRenderer>();
                        d.glyphs = Enumerable.Range(0, 6).Select(i => pz[$"dial_{i}"]).ToArray();
                        d.index = start; d.prompt = "Turn glyph dial";
                        if (!string.IsNullOrEmpty(o.P("owner")))
                        {
                            d.onlyPlayer = o.I("owner");
                            d.lockedPrompt = $"Only PLAYER {d.onlyPlayer + 1} can turn this";
                        }
                        Add(dials, o.P("lock"), o.I("index"), d);
                        break;
                    }
                    case "glyphlock":
                    {
                        var gl = AncientDungeonBuilder.Child(Group("Glyphs"), o.name).AddComponent<GlyphLock>();
                        gl.transform.position = c;
                        gl.code = o.P("code").Split(',').Select(int.Parse).ToArray();
                        Register(gl, o.P("id"));
                        break;
                    }
                    case "plaque":
                    {
                        var go = AncientDungeonBuilder.Child(Group("Glyphs"), o.name);
                        go.transform.position = bottom;
                        var sr = go.AddComponent<SpriteRenderer>();
                        sr.sprite = pz[$"plaque_{o.I("glyph")}"];
                        sr.sortingLayerName = MapLayers.SortFloor; sr.sortingOrder = 5;
                        break;
                    }
                    case "mazemap":
                    {
                        var go = AncientDungeonBuilder.Child(Group("Maze"), "MazeMap");
                        go.transform.position = new Vector3((o.x + o.w / 2f) / map.TileW, H - (o.y + o.h) / map.TileW, 0);
                        var sr = go.AddComponent<SpriteRenderer>();
                        sr.sprite = pz["maze_map"];
                        sr.sortingLayerName = MapLayers.SortFloor; sr.sortingOrder = 5;
                        break;
                    }
                    case "decal":
                    {
                        // painted floor sign (spike-field lines, start sign): drawn on the floor, never covers players
                        Flat(Group("Maze"), o.name, bottom, pz[o.P("decal")], 4);   // puzzle sprites are bottom-pivoted
                        break;
                    }
                    case "maze":
                    {
                        var go = AncientDungeonBuilder.Child(Group("Maze"), o.name);
                        var m = go.AddComponent<SpikeMaze>();
                        int tx = Mathf.RoundToInt(o.x / map.TileW), ty = Mathf.RoundToInt(o.y / map.TileW);
                        int tw = Mathf.RoundToInt(o.w / map.TileW), th = Mathf.RoundToInt(o.h / map.TileW);
                        m.min = new Vector2Int(tx, H - (ty + th)); m.size = new Vector2Int(tw, th);
                        m.safeCells = o.P("safe").Split(';').Select(s => s.Split(':'))
                            .Select(a => new Vector2Int(int.Parse(a[0]), H - 1 - int.Parse(a[1]))).ToArray();
                        var cp = o.P("checkpoint").Split(':');
                        m.checkpoint = new Vector2(int.Parse(cp[0]) + 0.5f, H - 1 - int.Parse(cp[1]) + 0.2f);
                        m.spikeSprite = ts["spikes_on"];
                        go.transform.position = new Vector3(m.min.x + tw / 2f, m.min.y + th / 2f, 0);
                        break;
                    }
                    case "brazier":
                    {
                        bool lit = o.B("lit");
                        var go = Standing(Group("Braziers"), o.name, bottom, ts[lit ? "brazier_lit" : "brazier_off"], 0.5f, MapLayers.Obstacle);
                        var box = go.AddComponent<BoxCollider2D>();
                        box.size = new Vector2(0.8f, 0.7f); box.offset = new Vector2(0, 0.4f);
                        var b = go.AddComponent<Brazier>();
                        b.lit = lit;
                        b.spriteRenderer = go.GetComponentInChildren<SpriteRenderer>();
                        b.litSprite = ts["brazier_lit"]; b.offSprite = ts["brazier_off"];
                        if (brazierCtrl)
                        {
                            b.fireAnimator = go.AddComponent<Animator>();
                            b.fireAnimator.runtimeAnimatorController = brazierCtrl;
                            go.AddComponent<AnimatorRandomStart>();
                        }
                        b.fireLight = MakeLight(go, new Vector2(0, 0.75f), new Color(1f, 0.59f, 0.27f), 5f, 1.0f, FlickerLight2D.Mode.Flame);
                        Add(boardBraziers, o.P("board"), o.I("index"), b);
                        break;
                    }
                    case "board":
                    {
                        var bb = AncientDungeonBuilder.Child(Group("Braziers"), o.name).AddComponent<BrazierBoard>();
                        bb.transform.position = c;
                        Register(bb, o.P("id"));
                        break;
                    }
                    case "rune":
                    {
                        int col = o.I("color");
                        var go = Flat(Group("Memory"), o.name, bottom, pz[$"rune_{col}_off"], 3);
                        var rt = go.AddComponent<RuneTile>();
                        rt.color = col;
                        rt.spriteRenderer = go.GetComponentInChildren<SpriteRenderer>();
                        rt.offSprite = pz[$"rune_{col}_off"]; rt.onSprite = pz[$"rune_{col}_on"];
                        rt.glowLight = MakeLight(go, new Vector2(0, 0.5f), RuneColors[col], 2.2f, 1.1f, null);
                        Add(runes, o.P("memory"), col, rt);
                        break;
                    }
                    case "display":
                    {
                        int col = o.I("color");
                        var go = AncientDungeonBuilder.Child(Group("Memory"), o.name);
                        go.transform.position = bottom;
                        var sr = go.AddComponent<SpriteRenderer>();
                        sr.sprite = pz[$"rune_{col}_off"];
                        sr.sortingLayerName = MapLayers.SortFloor; sr.sortingOrder = 5;
                        var rt = go.AddComponent<RuneTile>();
                        rt.color = col; rt.steppable = false; rt.spriteRenderer = sr;
                        rt.offSprite = pz[$"rune_{col}_off"]; rt.onSprite = pz[$"rune_{col}_on"];
                        rt.glowLight = MakeLight(go, new Vector2(0, 0.5f), RuneColors[col], 2.4f, 1.2f, null);
                        Add(displays, o.P("memory"), col, rt);
                        break;
                    }
                    case "arch":
                    {
                        var go = AncientDungeonBuilder.Child(Group("Doors"), o.name);
                        go.transform.position = new Vector3((o.x + o.w / 2f) / map.TileW, H - (o.y + o.h) / map.TileW, 0);
                        var sr = go.AddComponent<SpriteRenderer>();
                        sr.sprite = pz["great_arch"];
                        sr.sortingLayerName = MapLayers.SortFloor; sr.sortingOrder = 6;
                        break;
                    }
                    case "crystal":
                    {
                        var go = Standing(Group("Memory"), o.name, bottom, pz["crystal"], 0f, MapLayers.Obstacle);
                        SmallCollider(go);
                        var mc = go.AddComponent<MemoryCrystal>();
                        mc.prompt = "Touch the crystal";
                        crystals.Add((mc, o.P("memory")));
                        break;
                    }
                    case "memory":
                    {
                        var mp = AncientDungeonBuilder.Child(Group("Memory"), o.name).AddComponent<MemoryPuzzle>();
                        mp.transform.position = c;
                        mp.sequence = o.P("seq").Split(',').Select(int.Parse).ToArray();
                        Register(mp, o.P("id"));
                        break;
                    }
                    case "orb":
                    case "altar":
                    {
                        int col = o.I("color");
                        // in front of the pedestal (same cell, a hair lower so it sorts on top), floating at its top
                        var go = Standing(Group("Orbs"), o.name, bottom + new Vector3(0, -0.02f, 0), pz[$"orb_{col}"], 1.02f, MapLayers.Walkable);
                        var sr = go.GetComponentInChildren<SpriteRenderer>();
                        var glow = MakeLight(go, new Vector2(0, 1.5f), OrbColors[col], 1.6f, 0.9f, null);
                        if (o.type == "orb")
                        {
                            var op = go.AddComponent<OrbPickup>();
                            op.color = col; op.orb = sr; op.glow = glow;
                            orbs.Add((op, o.P("source")));
                        }
                        else
                        {
                            var oa = go.AddComponent<OrbAltar>();
                            oa.color = col; oa.orb = sr; oa.glow = glow;
                            sr.enabled = false;
                        }
                        break;
                    }
                    case "orbcount":
                    {
                        var oc = AncientDungeonBuilder.Child(Group("Orbs"), o.name).AddComponent<OrbCountSignal>();
                        oc.transform.position = c;
                        oc.count = o.I("count", 4);
                        game.orbsRequired = oc.count;
                        Register(oc, o.P("id"));
                        break;
                    }
                    case "door":
                    {
                        var dc = o.P("orient") == "h" ? FrontGate(Group("Doors"), o, map, pz, ts) : SideGate(Group("Doors"), o, map, ts, pz);
                        var pd = dc.gameObject.AddComponent<PuzzleDoor>();
                        pd.door = dc; pd.message = o.P("message");
                        pd.requireAll = !o.B("any");
                        pd.latch = o.P("latch") != "false";
                        doors.Add((pd, o.P("requires")));
                        break;
                    }
                    case "picture":
                    {
                        // changing picture: n stone slots + a timer bar; pattern and answer change every `period` seconds
                        int n = o.I("slots");
                        var go = AncientDungeonBuilder.Child(Group("Pictures"), o.name);
                        float left = o.x / map.TileW, row = H - (o.y + o.h) / map.TileW;
                        go.transform.position = new Vector3(left, row, 0);
                        int layer = string.IsNullOrEmpty(o.P("view")) ? 0 : LayerMask.NameToLayer(o.I("view") == 0 ? ViewP1 : ViewP2);
                        var cp = go.AddComponent<ChangingPicture>();
                        cp.kind = o.P("kind") switch { "dials" => ChangingPicture.Kind.Dials, "levers" => ChangingPicture.Kind.Levers, _ => ChangingPicture.Kind.Runes };
                        cp.period = o.F("period");
                        cp.slots = new SpriteRenderer[n];
                        SpriteRenderer Spr(string name, Sprite sp, Vector3 pos, int order)
                        {
                            var c = AncientDungeonBuilder.Child(go, name);
                            c.layer = layer; c.transform.localPosition = pos;
                            var r = c.AddComponent<SpriteRenderer>();
                            r.sprite = sp; r.sortingLayerName = MapLayers.SortFloor; r.sortingOrder = order;
                            if (Unlit) r.sharedMaterial = Unlit;        // always readable, whatever the room light
                            return r;
                        }
                        // every slot is 2x2 tiles; `cols` lays them out as a grid (the lever picture mirrors the 4 levers)
                        int cols = Mathf.Max(1, o.I("cols", n)), rows = (n + cols - 1) / cols;
                        for (int i = 0; i < n; i++)
                        {
                            var at = new Vector3(2 * (i % cols) + 1, 2 * (rows - 1 - i / cols), 0);
                            Spr($"frame{i}", pz["pic_frame"], at, 4);
                            cp.slots[i] = Spr($"slot{i}", pz["pic_frame"], at, 5);
                        }
                        var bar = Spr("TimerBar", pz["pic_bar"], new Vector3(cols, -0.8f, 0), 5);
                        bar.transform.localScale = new Vector3(cols * 2, 1.5f, 1);
                        cp.timerBar = bar.transform;
                        cp.symbols = cp.kind switch
                        {
                            ChangingPicture.Kind.Runes => Enumerable.Range(0, 4).Select(i => pz[$"pic_rune_{i}"]).ToArray(),
                            ChangingPicture.Kind.Dials => Enumerable.Range(0, 6).Select(i => pz[$"plaque_{i}"]).ToArray(),
                            _ => new[] { pz["pic_down"], pz["pic_up"] },
                        };
                        cp.solvedMessage = cp.kind switch
                        {
                            ChangingPicture.Kind.Runes => "Color rune picture solved!",
                            ChangingPicture.Kind.Dials => "Glyph picture solved!",
                            _ => "Lever picture solved!",
                        };
                        pictures.Add((cp, o.P("group")));
                        break;
                    }
                    case "lamp":
                    {
                        // sun disc in the floor: lights up for each correct dial of the glyph lock
                        var go = AncientDungeonBuilder.Child(Group("Glyphs"), o.name);
                        go.transform.position = bottom;
                        var sr = go.AddComponent<SpriteRenderer>();
                        sr.sprite = pz["lamp_off"];
                        sr.sortingLayerName = MapLayers.SortFloor; sr.sortingOrder = 4;
                        if (Unlit) sr.sharedMaterial = Unlit;
                        // private: only the camera of player `view` renders it (see SetupCoopCamera)
                        if (!string.IsNullOrEmpty(o.P("view"))) go.layer = LayerMask.NameToLayer(o.I("view") == 0 ? ViewP1 : ViewP2);
                        Add(lamps, o.P("lock"), o.I("index"), sr);
                        break;
                    }
                    case "carving":
                    {
                        // small optional clue carved into the floor; read it like a tablet
                        var go = AncientDungeonBuilder.Child(Group("Clues"), o.name);
                        go.transform.position = bottom;
                        var sr = go.AddComponent<SpriteRenderer>();
                        sr.sprite = pz["carving"];
                        sr.sortingLayerName = MapLayers.SortFloor; sr.sortingOrder = 4;
                        var tb = go.AddComponent<Tablet>();
                        tb.text = o.P("text"); tb.prompt = "Read the carving";
                        tb.interactOffset = new Vector2(0, 0.5f);
                        break;
                    }
                    case "statue":
                    {
                        // Maya statue decoration (any size, whole or broken); fragments on the floor are walkable
                        bool solid = o.B("solid");
                        int fw = Mathf.Max(1, o.I("fw"));
                        var go = Standing(Group("Statues"), o.name, bottom, pz[o.P("sprite")], 0f,
                            solid ? MapLayers.Obstacle : "Default");
                        if (solid)
                        {
                            var box = go.AddComponent<BoxCollider2D>();
                            box.size = new Vector2(fw - 0.2f, 0.6f); box.offset = new Vector2(0, 0.3f);
                        }
                        break;
                    }
                    case "tablet":
                    {
                        var go = Standing(Group("Tablets"), "Tablet", bottom, pz["tablet"], 0f, MapLayers.Obstacle);
                        SmallCollider(go);
                        var tb = go.AddComponent<Tablet>();
                        tb.text = o.P("text"); tb.prompt = "Read the stele";
                        break;
                    }
                    case "splitzone":
                        _splitZones.Add(new Rect(o.x / map.TileW, H - (o.y + o.h) / map.TileW, o.w / map.TileW, o.h / map.TileW));
                        break;
                    case "zone":
                    {
                        var go = AncientDungeonBuilder.Child(Group("Zones"), o.name);
                        var z = go.AddComponent<ZoneMessage>();
                        z.kind = o.P("kind") == "win" ? ZoneMessage.Kind.Win : ZoneMessage.Kind.Title;
                        z.text = o.P("text");
                        z.area = new Rect(o.x / map.TileW, H - (o.y + o.h) / map.TileW, o.w / map.TileW, o.h / map.TileW);
                        go.transform.position = z.area.center;
                        break;
                    }
                    default:
                        Debug.LogWarning($"[PuzzleDungeon] Unknown puzzle object type '{o.type}' ({o.name}).");
                        break;
                }
            }

            // --- wiring
            foreach (var (gid, inputs) in plateGroups)
            {
                var sg = AncientDungeonBuilder.Child(Group("Plates"), "Group_" + gid).AddComponent<SignalGroup>();
                sg.inputs = inputs.ToArray();
                sg.latch = gid != "twin";   // the seal needs both plates held while it opens
                if (gid == "crates") sg.solvedMessage = "The three plates have sunk!";
                Register(sg, gid);
            }
            // changing pictures: their inputs, and one seal per group that needs every picture solved
            foreach (var (cp, _) in pictures)
            {
                if (cp.kind == ChangingPicture.Kind.Runes && runes.TryGetValue("pic_runes", out var rs)) cp.runes = rs.Values.ToArray();
                if (cp.kind == ChangingPicture.Kind.Dials && dials.TryGetValue("pic_dials", out var ds)) cp.dials = ds.Values.ToArray();
                if (cp.kind == ChangingPicture.Kind.Levers && boardLevers.TryGetValue("pic_levers", out var ls)) cp.levers = ls.Values.ToArray();
            }
            foreach (var grp in pictures.Where(p => p.group != "").GroupBy(p => p.group))
            {
                var sg = AncientDungeonBuilder.Child(Group("Pictures"), "Seal_" + grp.Key).AddComponent<SignalGroup>();
                sg.inputs = grp.Select(p => (PuzzleSignal)p.pic).ToArray();
                sg.solvedMessage = "All three pictures solved - a seal on the Great Gate lights up!";
                Register(sg, grp.Key);
            }
            foreach (var (lockId, ds) in dials)
                if (signals.TryGetValue(lockId, out var s) && s is GlyphLock gl)
                {
                    gl.dials = ds.Values.ToArray();
                    if (lamps.TryGetValue(lockId, out var ls))
                    {
                        gl.lamps = ls.Values.ToArray();
                        gl.lampOff = pz["lamp_off"]; gl.lampOn = pz["lamp_on"];
                    }
                }
            foreach (var (boardId, bs) in boardBraziers)
                if (signals.TryGetValue(boardId, out var s) && s is BrazierBoard bb)
                {
                    bb.braziers = bs.Values.ToArray();
                    bb.levers = boardLevers.TryGetValue(boardId, out var ls) ? ls.Values.ToArray() : new Lever[0];
                }
            foreach (var (memId, rs) in runes)
                if (signals.TryGetValue(memId, out var s) && s is MemoryPuzzle mp)
                {
                    mp.tiles = rs.Values.ToArray();
                    mp.display = displays.TryGetValue(memId, out var ds2) ? ds2.Values.ToArray() : new RuneTile[0];
                }
            foreach (var (mc, mem) in crystals) mc.puzzle = signals.TryGetValue(mem, out var s) ? s as MemoryPuzzle : null;
            foreach (var (op, src) in orbs) op.source = Resolve(signals, src);
            game.mapOrbs = orbs.Select(x => x.o.color).Distinct().OrderBy(x => x).ToArray();   // HUD shows only the orbs of this map
            foreach (var (pd, req) in doors)
                pd.requires = req.Split(',').Where(x => x != "").Select(x => Resolve(signals, x)).Where(x => x).ToArray();

            // --- players + split-screen camera (co-op: P1 = WASD + E, P2 = arrows + Enter)
            var p1 = GameObject.FindGameObjectWithTag("Player");
            GameObject p2 = null;
            var p2Start = map.groups.TryGetValue("Spawns", out var sp) ? sp.FirstOrDefault(s => s.type == "player2_start") : null;
            if (p1)
            {
                p1.name = "Player 1";
                SetupPlayer(p1, 0, TopDownPlayer.Controls.WASD, UnityEngine.InputSystem.Key.E, UnityEngine.InputSystem.Key.Space, "E");
                if (p2Start != null)
                {
                    p2 = CreatePlayer2(map.World(p2Start.x, p2Start.y), root.scene);
                    SetupPlayer(p2, 1, TopDownPlayer.Controls.Arrows, UnityEngine.InputSystem.Key.Enter, UnityEngine.InputSystem.Key.NumpadEnter, "Enter");
                }
                SetupCoopCamera(p1.transform, p2 ? p2.transform : null);
            }

            Debug.Log($"[PuzzleDungeon] Built {objs.Count} puzzle objects, {signals.Count} signals, {doors.Count} puzzle doors, {orbs.Count} orbs.");
        }

        // ------------------------------------------------------------------ gates

        /// <summary>
        /// Hidden wall across a west-east corridor: wall top (caps) ending in a wall face, drawn with the map's own
        /// wall tiles so it looks like part of the temple. Opening sinks it into the floor, cell by cell.
        /// </summary>
        /// <summary>Unlit sprite material: puzzle symbols that must be read keep their full colour in dark rooms.</summary>
        static Material Unlit => _unlit ? _unlit : _unlit =
            AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat");
        static Material _unlit;

        /// <summary>Light signs of a hidden wall: jade light in the crack when a player is near, drag marks on the floor.</summary>
        static void WallHint(DoorController dc, Dictionary<string, Sprite> pz, Vector3 crackLocal, Vector3? scuffWorld)
        {
            var g = AncientDungeonBuilder.Child(dc.gameObject, "CrackGlow");
            g.transform.localPosition = crackLocal;
            var sr = g.AddComponent<SpriteRenderer>();
            sr.sprite = pz["wall_glow"]; sr.sortingLayerName = MapLayers.SortObjects; sr.sortingOrder = 20;
            sr.color = new Color(1, 1, 1, 0);
            if (Unlit) sr.sharedMaterial = Unlit;
            var hint = g.AddComponent<HiddenWallHint>();
            hint.door = dc; hint.glow = sr;
            if (scuffWorld.HasValue)
            {
                var sc = AncientDungeonBuilder.Child(dc.transform.parent.gameObject, dc.name + "_Scuff");
                sc.transform.position = scuffWorld.Value;
                var r = sc.AddComponent<SpriteRenderer>();
                r.sprite = pz["scuff"]; r.sortingLayerName = MapLayers.SortFloor; r.sortingOrder = 3;
            }
        }

        static DoorController SideGate(GameObject parent, TmxObject o, TmxMap map, Dictionary<string, Sprite> ts, Dictionary<string, Sprite> pz)
        {
            int n = Mathf.RoundToInt(o.h / map.TileW);
            float left = o.x / map.TileW, top = map.H - o.y / map.TileW;
            var go = AncientDungeonBuilder.Child(parent, o.name);
            go.layer = LayerMask.NameToLayer(MapLayers.Door);
            go.transform.position = new Vector3(left + 0.5f, top - n, 0);
            go.AddComponent<SortingGroup>().sortingLayerName = MapLayers.SortObjects;
            var dc = go.AddComponent<DoorController>();
            dc.side = "puzzle";
            dc.cells = new SpriteRenderer[n]; dc.openSprites = new Sprite[n]; dc.closedSprites = new Sprite[n];
            for (int k = 0; k < n; k++)
            {
                int row = k == 0 ? 0 : (k == n - 1 ? 2 : 1);
                var cell = AncientDungeonBuilder.Child(go, $"r{k}c0");
                cell.transform.localPosition = new Vector3(0, n - 0.5f - k, 0);
                var sr = cell.AddComponent<SpriteRenderer>();
                sr.sortingLayerName = MapLayers.SortObjects;
                dc.cells[k] = sr;
                string th = o.P("wall") == "c" ? "c" : "d";
                dc.openSprites[k] = null;
                dc.closedSprites[k] = ts[k < n - 2 ? "cap_10" : (k == n - 2 ? $"{th}_up_plain" : $"{th}_low_crack")];
            }
            var box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(1, n); box.offset = new Vector2(0, n / 2f);
            dc.blocker = box;
            dc.SetInitial(true);
            WallHint(dc, pz, Vector3.zero, null);
            return dc;
        }

        /// <summary>
        /// Door set into a north wall (north-south corridors), blocking its bottom row. Ordinary doors are hidden
        /// walls that continue the room's wall (face, upper face, wall top); the Great Gate is a carved stone door.
        /// </summary>
        static DoorController FrontGate(GameObject parent, TmxObject o, TmxMap map, Dictionary<string, Sprite> pz, Dictionary<string, Sprite> ts)
        {
            int n = Mathf.RoundToInt(o.w / map.TileW);
            float left = o.x / map.TileW, bottom = map.H - o.y / map.TileW - 1;
            string kind = o.P("kind") switch { "seal" => "seal_h", "great" => "great", _ => "gate_h" };
            var go = AncientDungeonBuilder.Child(parent, o.name);
            go.layer = LayerMask.NameToLayer(MapLayers.Door);
            go.transform.position = new Vector3(left, bottom, 0);
            go.AddComponent<SortingGroup>().sortingLayerName = MapLayers.SortObjects;
            var dc = go.AddComponent<DoorController>();
            dc.side = "puzzle";
            bool great = kind == "great";
            string th = o.P("wall") == "c" ? "c" : "d";
            int rows = great ? 1 : 3;                 // hidden wall: face, upper face and wall top
            var cells = new List<SpriteRenderer>(); var open = new List<Sprite>(); var closed = new List<Sprite>();
            for (int r = rows - 1; r >= 0; r--)       // top row first, so opening sinks the wall from the top down
                for (int k = 0; k < n; k++)
                {
                    var cell = AncientDungeonBuilder.Child(go, $"r{r}c{k}");
                    cell.transform.localPosition = new Vector3(k + 0.5f, great ? r : r + 0.5f, 0);   // tileset sprites are centre-pivoted
                    var sr = cell.AddComponent<SpriteRenderer>();
                    sr.sortingLayerName = MapLayers.SortObjects;
                    cells.Add(sr);
                    if (great)
                    {
                        open.Add(pz.TryGetValue($"great_open_c{k}", out var so) ? so : pz[$"great_open_{(k == 0 ? "l" : k == n - 1 ? "r" : "m")}"]);
                        closed.Add(pz.TryGetValue($"great_closed_c{k}", out var sc) ? sc : pz[$"great_closed_{(k == 0 ? "l" : k == n - 1 ? "r" : "m")}"]);
                    }
                    else
                    {
                        open.Add(null);
                        closed.Add(ts[r == 2 ? "cap_1" : r == 1 ? $"{th}_up_plain" : $"{th}_low_{(k == n / 2 ? "crack" : "plain")}"]);
                    }
                }
            dc.cells = cells.ToArray(); dc.openSprites = open.ToArray(); dc.closedSprites = closed.ToArray();
            if (!great) dc.stepDelay = 0.03f;
            var box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(n, 1); box.offset = new Vector2(n / 2f, 0.5f);
            dc.blocker = box;
            dc.SetInitial(true);
            if (!great) WallHint(dc, pz, new Vector3(n / 2 + 0.5f, 0, 0), go.transform.position + new Vector3(n / 2 + 0.5f, -1, 0));
            return dc;
        }

        // ------------------------------------------------------------------ players

        static void SetupPlayer(GameObject go, int index, TopDownPlayer.Controls controls, UnityEngine.InputSystem.Key key, UnityEngine.InputSystem.Key alt, string label)
        {
            var tp = go.GetComponent<TopDownPlayer>();
            tp.playerIndex = index; tp.controls = controls;
            var pi = go.GetComponent<PlayerInteractor>();
            if (!pi) pi = go.AddComponent<PlayerInteractor>();
            pi.key = key; pi.altKey = alt; pi.keyLabel = label;
        }

        static GameObject CreatePlayer2(Vector2 pos, UnityEngine.SceneManagement.Scene scene)
        {
            var go = new GameObject(Player2Name) { tag = "Player" };
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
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
            sr.sprite = AssetDatabase.LoadAllAssetsAtPath(Player2Sprite).OfType<Sprite>().OrderBy(s => s.name).FirstOrDefault();
            if (sr.sprite) body.transform.localPosition = new Vector3(0, -sr.sprite.bounds.min.y, 0);
            go.AddComponent<TopDownPlayer>().body = sr;
            return go;
        }

        const string ViewP1 = "ViewP1", ViewP2 = "ViewP2";
        static readonly List<Rect> _splitZones = new();

        static void SetupCoopCamera(Transform p1, Transform p2)
        {
            var cam = Camera.main;
            if (!cam) return;
            // split screen needs a per-camera viewport rect, which the Pixel Perfect Camera does not support
            var ppc = cam.GetComponent<PixelPerfectCamera>();
            if (ppc) UnityEngine.Object.DestroyImmediate(ppc);
            var follow = cam.GetComponent<CameraFollow2D>();
            if (follow) UnityEngine.Object.DestroyImmediate(follow);
            cam.orthographicSize = 6.75f;
            cam.backgroundColor = new Color(0.05f, 0.035f, 0.02f);   // warm void (Maya theme)

            var old = GameObject.Find("Camera P2");
            if (old) UnityEngine.Object.DestroyImmediate(old);
            Camera cam2 = null;
            if (p2)
            {
                var go2 = new GameObject("Camera P2");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go2, cam.gameObject.scene);
                cam2 = go2.AddComponent<Camera>();
                go2.AddComponent<UniversalAdditionalCameraData>();
                cam2.orthographic = true; cam2.orthographicSize = cam.orthographicSize;
                cam2.clearFlags = CameraClearFlags.SolidColor; cam2.backgroundColor = cam.backgroundColor;
                cam2.depth = cam.depth + 1;
                cam2.rect = new Rect(0.5f, 0, 0.5f, 1);
                cam2.enabled = false;
                go2.transform.position = new Vector3(p2.position.x, p2.position.y, -10);
            }
            var cc = cam.GetComponent<CoopCamera>();
            if (!cc) cc = cam.gameObject.AddComponent<CoopCamera>();
            cc.player1 = p1; cc.player2 = p2; cc.secondCamera = cam2;
            cc.splitZones = _splitZones.ToArray();
            // private layers: P1's view never draws P2-only things and vice versa
            int v1 = LayerMask.NameToLayer(ViewP1), v2 = LayerMask.NameToLayer(ViewP2);
            if (v1 < 0 || v2 < 0) Debug.LogError($"[PuzzleDungeon] Add the layers '{ViewP1}' and '{ViewP2}' (Project Settings > Tags and Layers).");
            else
            {
                cam.cullingMask = ~0 & ~(1 << v2);
                if (cam2) cam2.cullingMask = ~0 & ~(1 << v1);
            }
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>
        /// Depth by height on screen: every standing thing (pillars, statues, doors, players...) sorts by the Y of its
        /// pivot, which sits at its feet. A player standing above a pillar's base draws behind the pillar, one standing
        /// below it draws in front. Only the base of each prop has a collider, so the upper part can be walked behind.
        /// </summary>
        static void ApplyYSort(GameObject root)
        {
            var groups = root.GetComponentsInChildren<SortingGroup>(true).ToList();
            foreach (var p in GameObject.FindGameObjectsWithTag("Player"))
            {
                var g = p.GetComponent<SortingGroup>();
                if (!g) { g = p.AddComponent<SortingGroup>(); g.sortingLayerName = MapLayers.SortObjects; }
                if (!groups.Contains(g)) groups.Add(g);
            }
            int moving = 0;
            foreach (var g in groups)
            {
                if (g.GetComponentsInParent<SortingGroup>(true).Length > 1) continue;   // nested: parent group decides
                var ys = g.GetComponent<YSortOrder>();
                if (!ys) ys = g.gameObject.AddComponent<YSortOrder>();
                var rb = g.GetComponent<Rigidbody2D>();
                ys.dynamic = g.CompareTag("Player") || (rb && rb.bodyType != RigidbodyType2D.Static) || g.GetComponent<OrbPickup>();
                if (ys.dynamic) moving++;
                ys.Apply();
                EditorUtility.SetDirty(ys);
            }
            Debug.Log($"[PuzzleDungeon] Y-sort on {groups.Count} objects ({moving} moving).");
        }

        /// <summary>Object standing on the floor: pivot at the bottom of its cell, Y-sorted with the player.</summary>
        static GameObject Standing(GameObject parent, string name, Vector3 bottom, Sprite sprite, float spriteY, string layer)
        {
            var go = AncientDungeonBuilder.Child(parent, name);
            go.transform.position = bottom;
            go.layer = LayerMask.NameToLayer(layer);
            go.AddComponent<SortingGroup>().sortingLayerName = MapLayers.SortObjects;
            var cell = AncientDungeonBuilder.Child(go, "r0c0");
            cell.layer = go.layer;
            cell.transform.localPosition = new Vector3(0, spriteY, 0);
            var sr = cell.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingLayerName = MapLayers.SortObjects;
            return go;
        }

        /// <summary>Object drawn on the floor (plates, runes): never covers the player.</summary>
        static GameObject Flat(GameObject parent, string name, Vector3 bottom, Sprite sprite, int order)
        {
            var go = AncientDungeonBuilder.Child(parent, name);
            go.transform.position = bottom;
            go.layer = LayerMask.NameToLayer(MapLayers.Walkable);
            var cell = AncientDungeonBuilder.Child(go, "r0c0");
            cell.layer = go.layer;
            var sr = cell.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingLayerName = MapLayers.SortFloor;
            sr.sortingOrder = order;
            return go;
        }

        static void SmallCollider(GameObject go)
        {
            var box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(0.7f, 0.5f); box.offset = new Vector2(0, 0.3f);
        }

        static Light2D MakeLight(GameObject parent, Vector2 local, Color color, float radius, float intensity, FlickerLight2D.Mode? flicker)
        {
            var go = AncientDungeonBuilder.Child(parent, "Light");
            go.transform.localPosition = local;
            var l = go.AddComponent<Light2D>();
            l.lightType = Light2D.LightType.Point;
            l.pointLightOuterRadius = radius; l.pointLightInnerRadius = 0f;
            l.falloffIntensity = 0.75f; l.intensity = intensity; l.color = color;
            AncientDungeonBuilder.ApplyToAllSortingLayers(l);
            if (flicker.HasValue)
            {
                var fl = go.AddComponent<FlickerLight2D>();
                fl.mode = flicker.Value; fl.intensityAmount = 0.12f; fl.radiusAmount = 0.04f; fl.wobble = 0.04f; fl.speed = 3f;
            }
            return l;
        }

        static PuzzleSignal Resolve(Dictionary<string, PuzzleSignal> signals, string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (signals.TryGetValue(id, out var s)) return s;
            Debug.LogError($"[PuzzleDungeon] No puzzle signal with id '{id}'.");
            return null;
        }

        static void Add<T>(Dictionary<string, SortedDictionary<int, T>> d, string key, int index, T v)
        {
            if (!d.TryGetValue(key, out var m)) d[key] = m = new SortedDictionary<int, T>();
            m[index] = v;
        }

        static void AddToBuildSettings()
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == ScenePath)) return;
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
