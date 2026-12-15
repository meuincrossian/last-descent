using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using UnityEngine;

namespace AncientDungeon.EditorTools
{
    public class TmxObject
    {
        public string name, type;
        public float x, y, w, h;
        public Dictionary<string, string> props = new();

        public string P(string key, string def = "") => props.TryGetValue(key, out var v) ? v : def;
        public int I(string key, int def = 0) => int.TryParse(P(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : def;
        public float F(string key, float def = 0) => float.TryParse(P(key), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : def;
        public bool B(string key) => P(key) == "true";
    }

    /// <summary>Minimal reader for the Ancient Dungeon Tiled map (CSV layers, one tileset, firstgid 1).</summary>
    public class TmxMap
    {
        public int W, H, TileW = 16;
        public readonly Dictionary<string, int[,]> layers = new();
        public readonly Dictionary<string, List<TmxObject>> groups = new();
        public readonly Dictionary<int, string> tileName = new();
        public readonly Dictionary<int, Dictionary<string, string>> tileProps = new();
        public int columns, texH;

        public static TmxMap Load(string tmxPath, string tsxPath)
        {
            var m = new TmxMap();
            var root = XDocument.Load(tmxPath).Root;
            m.W = (int)root.Attribute("width");
            m.H = (int)root.Attribute("height");
            m.TileW = (int)root.Attribute("tilewidth");

            foreach (var l in root.Elements("layer"))
            {
                var vals = l.Element("data").Value
                    .Split(new[] { ',', '\n', '\r', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(v => (int)(uint.Parse(v) & 0x1FFFFFFF)).ToArray();
                var a = new int[m.W, m.H];
                for (int i = 0; i < vals.Length; i++) a[i % m.W, i / m.W] = vals[i];
                m.layers[(string)l.Attribute("name")] = a;
            }

            foreach (var g in root.Elements("objectgroup"))
                m.groups[(string)g.Attribute("name")] = g.Elements("object").Select(o => new TmxObject
                {
                    name = (string)o.Attribute("name"),
                    type = (string)o.Attribute("type"),
                    x = Fl(o, "x"), y = Fl(o, "y"), w = Fl(o, "width"), h = Fl(o, "height"),
                    props = o.Element("properties")?.Elements("property")
                        .ToDictionary(p => (string)p.Attribute("name"), p => (string)p.Attribute("value")) ?? new()
                }).ToList();

            var tsx = XDocument.Load(tsxPath).Root;
            m.columns = (int)tsx.Attribute("columns");
            m.texH = (int)tsx.Element("image").Attribute("height");
            foreach (var t in tsx.Elements("tile"))
            {
                int gid = (int)t.Attribute("id") + 1;
                var p = t.Element("properties").Elements("property")
                    .ToDictionary(e => (string)e.Attribute("name"), e => (string)e.Attribute("value"));
                m.tileProps[gid] = p;
                m.tileName[gid] = p["name"];
            }
            return m;
        }

        static float Fl(XElement e, string a) =>
            e.Attribute(a) == null ? 0 : float.Parse((string)e.Attribute(a), CultureInfo.InvariantCulture);

        public bool Flag(int gid, string key) =>
            tileProps.TryGetValue(gid, out var p) && p.TryGetValue(key, out var v) && v == "true";

        public string Name(int gid) => tileName.TryGetValue(gid, out var n) ? n : null;

        /// <summary>Tiled cell (tx,ty) → Unity tilemap cell.</summary>
        public Vector3Int Cell(int tx, int ty) => new(tx, H - 1 - ty, 0);

        /// <summary>Tiled pixel → Unity world.</summary>
        public Vector2 World(float px, float py) => new(px / TileW, H - py / TileW);

        /// <summary>"#AARRGGBB" → Color.</summary>
        public static Color ParseColor(string s)
        {
            if (string.IsNullOrEmpty(s)) return Color.white;
            s = s.TrimStart('#');
            if (s.Length == 8) s = s.Substring(2) + s.Substring(0, 2);
            ColorUtility.TryParseHtmlString("#" + s, out var c);
            return c;
        }
    }
}
