using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LastDescent.EditorTools
{
    /// <summary>
    /// Writes small placeholder sprites (bullets, FX, pickup icons) as PNG files into the Player data folder,
    /// and crops icons out of the art pack sheets that are imported as a single sprite.
    /// </summary>
    internal static class PlayerSpriteFactory
    {
        private const int Ppu = 32;

        /// <summary>Draw a <paramref name="w"/>×<paramref name="h"/> sprite with a per-pixel function and import it.</summary>
        public static Sprite Procedural(string folder, string name, int w, int h, Func<int, int, Color> pixel)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, pixel(x, y));
            return Save(folder, name, tex, Ppu);
        }

        /// <summary>Crop a region (pixel rect, origin top-left) out of a PNG and import it, optionally tinted.</summary>
        public static Sprite Crop(string folder, string name, string sourcePng, RectInt topLeftRect, Color tint, float ppu)
        {
            var src = new Texture2D(2, 2);
            if (!File.Exists(sourcePng) || !src.LoadImage(File.ReadAllBytes(sourcePng)))
            {
                Debug.LogWarning($"[LD] PlayerBuilder: cannot read {sourcePng}");
                return null;
            }
            int y0 = src.height - topLeftRect.y - topLeftRect.height;
            var tex = new Texture2D(topLeftRect.width, topLeftRect.height, TextureFormat.RGBA32, false);
            for (int y = 0; y < topLeftRect.height; y++)
                for (int x = 0; x < topLeftRect.width; x++)
                    tex.SetPixel(x, y, src.GetPixel(topLeftRect.x + x, y0 + y) * tint);
            UnityEngine.Object.DestroyImmediate(src);
            return Save(folder, name, tex, ppu);
        }

        private static Sprite Save(string folder, string name, Texture2D tex, float ppu)
        {
            tex.Apply();
            string path = $"{folder}/{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = ppu;
            imp.filterMode = FilterMode.Point;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // ---- shape helpers -------------------------------------------------------------------

        /// <summary>Filled circle with a soft 1px rim.</summary>
        public static Func<int, int, Color> Circle(int size, Color fill, Color rim) => (x, y) =>
        {
            float c = (size - 1) * 0.5f, r = size * 0.5f;
            float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
            return d > r ? Color.clear : d > r - 1.2f ? rim : fill;
        };

        /// <summary>Ring (explosion shock wave).</summary>
        public static Func<int, int, Color> Ring(int size, Color color, float thickness) => (x, y) =>
        {
            float c = (size - 1) * 0.5f, r = size * 0.5f;
            float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
            if (d > r) return Color.clear;
            float a = Mathf.Clamp01(1f - Mathf.Abs(d - (r - thickness)) / thickness);
            var col = color; col.a *= a; return col;
        };

        /// <summary>Crescent arc pointing right (+x), used for melee slashes.</summary>
        public static Func<int, int, Color> Slash(int size, Color color) => (x, y) =>
        {
            float c = (size - 1) * 0.5f;
            float dx = x - c, dy = y - c;
            float d = Mathf.Sqrt(dx * dx + dy * dy) / (size * 0.5f);
            float ang = Mathf.Abs(Mathf.Atan2(dy, dx) * Mathf.Rad2Deg);
            if (d > 1f || d < 0.62f || ang > 70f) return Color.clear;
            var col = color; col.a *= (1f - ang / 70f) * Mathf.Clamp01((1f - d) * 6f + 0.3f); return col;
        };

        /// <summary>Horizontal capsule (bullets, arrows) pointing right.</summary>
        public static Func<int, int, Color> Capsule(int w, int h, Color fill, Color tip) => (x, y) =>
        {
            float cy = (h - 1) * 0.5f, r = h * 0.5f;
            float cx = Mathf.Clamp(x, r - 0.5f, w - r - 0.5f);
            float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
            if (d > r) return Color.clear;
            return x > w - h ? tip : fill;
        };

        /// <summary>Diamond (energy crystal).</summary>
        public static Func<int, int, Color> Diamond(int size, Color fill, Color rim) => (x, y) =>
        {
            float c = (size - 1) * 0.5f;
            float d = (Mathf.Abs(x - c) + Mathf.Abs(y - c)) / (size * 0.5f);
            return d > 1f ? Color.clear : d > 0.8f ? rim : fill;
        };

        /// <summary>Square with rim (scrap).</summary>
        public static Func<int, int, Color> Box(int size, Color fill, Color rim) => (x, y) =>
            x == 0 || y == 0 || x == size - 1 || y == size - 1 ? rim : (x + y) % 5 == 0 ? rim : fill;

        /// <summary>Pixel heart.</summary>
        public static Func<int, int, Color> Heart(int size, Color fill) => (x, y) =>
        {
            float u = (x + 0.5f) / size * 2.4f - 1.2f, v = (y + 0.5f) / size * 2.4f - 1.1f;
            float f = Mathf.Pow(u * u + v * v - 1f, 3f) - u * u * v * v * v;
            return f <= 0f ? fill : Color.clear;
        };

        /// <summary>Bow icon: arc + string.</summary>
        public static Func<int, int, Color> Bow(int size, Color wood, Color str) => (x, y) =>
        {
            float c = (size - 1) * 0.5f;
            float d = Mathf.Sqrt((x - 2) * (x - 2) + (y - c) * (y - c));
            if (Mathf.Abs(d - size * 0.62f) < 1.2f && x > 2) return wood;
            if (x == Mathf.RoundToInt(size * 0.32f) && Mathf.Abs(y - c) < size * 0.45f) return str;
            return Color.clear;
        };
    }
}
