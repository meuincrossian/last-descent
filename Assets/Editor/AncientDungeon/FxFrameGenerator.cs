using System.Collections.Generic;
using UnityEngine;

namespace AncientDungeon.EditorTools
{
    /// <summary>
    /// Builds extra animation frames from a single still pixel-art image by
    /// re-shading known palette colours (flames, glowing eyes, rune, portal).
    /// Images are Color32[w*h] stored top-down (index = y*w + x, y = 0 is the top row).
    /// </summary>
    public static class FxFrameGenerator
    {
        public enum Kind { Fire, Glow, Portal }

        static readonly Color32[] Fire =
        {
            new(236, 120, 40, 255), // outer
            new(252, 170, 60, 255), // mid
            new(255, 226, 120, 255) // core
        };

        public static readonly Color32[] LanternGlow = { new(236, 160, 70, 255), new(255, 214, 130, 255) };
        public static readonly Color32[] EyeGlow = { new(240, 120, 44, 255), new(255, 196, 110, 255), new(150, 230, 210, 255),
            new(60, 210, 180, 255), new(170, 255, 230, 255) };   // Maya theme: jade eyes
        public static readonly Color32[] RuneGlow =
            { new(96, 72, 160, 255), new(70, 54, 120, 255), new(150, 120, 230, 255), new(40, 30, 66, 255),
              // Maya theme: the same rune glow after recolouring to jade/turquoise
              new(67, 160, 141, 255), new(50, 120, 106, 255), new(114, 230, 206, 255), new(28, 66, 58, 255) };

        static readonly Color32 PortalRing = new(96, 56, 180, 255);
        static readonly Color32 PortalSpark = new(130, 220, 240, 255);

        static bool Eq(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a;

        static int FireLevel(Color32 c)
        {
            for (int i = 0; i < Fire.Length; i++) if (Eq(c, Fire[i])) return i;
            return -1;
        }

        public static List<Color32[]> Make(Kind kind, Color32[] src, int w, int h, int frames, int seed, Color32[] glow = null)
        {
            var list = new List<Color32[]> { (Color32[])src.Clone() };
            var rng = new System.Random(seed);
            for (int f = 1; f < frames; f++)
            {
                var img = (Color32[])src.Clone();
                switch (kind)
                {
                    case Kind.Fire: FireFrame(img, src, w, h, rng); break;
                    case Kind.Glow: GlowFrame(img, src, glow, Pulse(f, frames)); break;
                    case Kind.Portal: PortalFrame(img, src, w, h, rng, Pulse(f, frames)); break;
                }
                list.Add(img);
            }
            return list;
        }

        /// <summary>0 → 1 → 0 over the loop.</summary>
        static float Pulse(int f, int frames) => Mathf.Sin(Mathf.PI * f / frames);

        static void FireFrame(Color32[] img, Color32[] src, int w, int h, System.Random rng)
        {
            // 1. re-shade every flame pixel up/down one step (keeps the silhouette, makes it boil)
            for (int i = 0; i < src.Length; i++)
            {
                int lv = FireLevel(src[i]);
                if (lv < 0) continue;
                int d = rng.Next(4) switch { 0 => -1, 3 => 1, _ => 0 };
                img[i] = Fire[Mathf.Clamp(lv + d, 0, 2)];
            }

            // 2. tongues: per flame column, randomly lick 1-2 px higher or drop the tip a shade
            for (int x = 0; x < w; x++)
            {
                int top = -1;
                for (int y = 0; y < h; y++)
                    if (FireLevel(src[y * w + x]) >= 0) { top = y; break; }
                if (top < 0) continue;

                double r = rng.NextDouble();
                if (r < 0.40 && top - 1 >= 0)
                {
                    img[(top - 1) * w + x] = Fire[0];
                    if (r < 0.12 && top - 2 >= 0) img[(top - 2) * w + x] = Fire[0];
                }
                else if (r > 0.80)
                {
                    img[top * w + x] = Fire[0];
                }
            }

            // 3. a stray ember above the flame
            for (int tries = 0; tries < 6; tries++)
            {
                int x = rng.Next(w);
                int top = -1;
                for (int y = 0; y < h; y++)
                    if (FireLevel(src[y * w + x]) >= 0) { top = y; break; }
                int ey = top - 3 - rng.Next(2);
                if (top < 0 || ey < 0) continue;
                img[ey * w + x] = Fire[1];
                break;
            }
        }

        static void GlowFrame(Color32[] img, Color32[] src, Color32[] glow, float amount)
        {
            for (int i = 0; i < src.Length; i++)
            {
                foreach (var g in glow)
                {
                    if (!Eq(src[i], g)) continue;
                    img[i] = Brighten(src[i], amount * 0.45f);
                    break;
                }
            }
        }

        static void PortalFrame(Color32[] img, Color32[] src, int w, int h, System.Random rng, float amount)
        {
            for (int i = 0; i < src.Length; i++)
            {
                if (Eq(src[i], PortalRing)) img[i] = Brighten(src[i], amount * 0.35f);
                else if (Eq(src[i], PortalSpark) && rng.NextDouble() < 0.45)
                    img[i] = i % w > 0 ? src[i - 1] : PortalRing; // spark blinks out
            }
            // a new spark appears somewhere on the ring
            var ring = new List<int>();
            for (int i = 0; i < src.Length; i++) if (Eq(src[i], PortalRing)) ring.Add(i);
            if (ring.Count > 0) img[ring[rng.Next(ring.Count)]] = PortalSpark;
        }

        static Color32 Brighten(Color32 c, float t) => new(
            (byte)Mathf.RoundToInt(Mathf.Lerp(c.r, 255, t)),
            (byte)Mathf.RoundToInt(Mathf.Lerp(c.g, 255, t)),
            (byte)Mathf.RoundToInt(Mathf.Lerp(c.b, 255, t)),
            c.a);

        /// <summary>
        /// Scale2x / EPX pixel-art upscale (top-down arrays). Doubles the size and rounds
        /// diagonal edges without inventing new colours. Edges clamp, so tiles never bleed into each other.
        /// </summary>
        public static Color32[] Scale2x(Color32[] src, int w, int h)
        {
            var dst = new Color32[w * 2 * h * 2];
            int dw = w * 2;
            Color32 At(int x, int y) => src[Mathf.Clamp(y, 0, h - 1) * w + Mathf.Clamp(x, 0, w - 1)];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var p = At(x, y);
                var a = At(x, y - 1); // up
                var b = At(x + 1, y); // right
                var c = At(x - 1, y); // left
                var d = At(x, y + 1); // down
                var e0 = Eq(c, a) && !Eq(c, d) && !Eq(a, b) ? a : p;
                var e1 = Eq(a, b) && !Eq(a, c) && !Eq(b, d) ? b : p;
                var e2 = Eq(d, c) && !Eq(d, b) && !Eq(c, a) ? c : p;
                var e3 = Eq(b, d) && !Eq(b, a) && !Eq(d, c) ? d : p;
                int o = (y * 2) * dw + x * 2;
                dst[o] = e0; dst[o + 1] = e1;
                dst[o + dw] = e2; dst[o + dw + 1] = e3;
            }
            return dst;
        }

        public static bool Same(Color32[] a, Color32[] b)
        {
            for (int i = 0; i < a.Length; i++) if (!Eq(a[i], b[i])) return false;
            return true;
        }
    }
}
