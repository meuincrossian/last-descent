using System;
using System.Collections.Generic;
using LastDescent.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastDescent.FX
{
    /// <summary>
    /// Ids of the pixelfx sprite sheets shipped in <c>Resources/PixelFx</c>
    /// (MIT, https://github.com/patch-gg/pixelfx — see LICENSE-pixelfx.txt there).
    /// </summary>
    public static class PixelFxId
    {
        /// <summary>Small directional spark burst (normal hit).</summary>
        public const string HitSpark = "hit-spark";
        /// <summary>Big starburst with a ring (critical hit).</summary>
        public const string CritHit = "crit-hit";
        /// <summary>Bullet hitting a surface, debris flying back.</summary>
        public const string BulletImpact = "bullet-impact";
        /// <summary>Heavy ground slam with dust ring.</summary>
        public const string GroundSlam = "ground-slam";
        /// <summary>Arc slash in front of the character.</summary>
        public const string SwordSlash = "sword-slash";
        /// <summary>Straight forward stab.</summary>
        public const string Thrust = "thrust";
        /// <summary>Full spin slash around the character.</summary>
        public const string SpinSlash = "spin-slash";
        /// <summary>Single-shot muzzle flash.</summary>
        public const string MuzzlePistol = "muzzle-pistol";
        /// <summary>Wide shotgun muzzle blast.</summary>
        public const string MuzzleShotgun = "muzzle-shotgun";
        /// <summary>Fireball explosion with smoke.</summary>
        public const string SmallExplosion = "small-explosion";
        /// <summary>Dash streak ending in a strike flash ahead of the character.</summary>
        public const string DashStrike = "dash-strike";
        /// <summary>Holy bubble around the body.</summary>
        public const string DivineShield = "divine-shield";
        /// <summary>Rising green heal sparkles around the body.</summary>
        public const string Heal = "heal";
        /// <summary>Thorn vines whipping forward along the ground.</summary>
        public const string Thorns = "thorns";
        /// <summary>Roots snapping shut around a victim.</summary>
        public const string RootSnare = "root-snare";
        /// <summary>Big dark-purple blast.</summary>
        public const string DarkExplosion = "dark-explosion";
        /// <summary>Magic circle drawn on the ground (cast / telegraph).</summary>
        public const string MagicCircleCast = "magic-circle-cast";
        /// <summary>Dust puff (vanish / appear).</summary>
        public const string Poof = "poof";
        /// <summary>Portal opening on the ground (enemy arrives).</summary>
        public const string SpawnPortal = "spawn-portal";
        /// <summary>Something rising from a summoning glyph.</summary>
        public const string SummonRise = "summon-rise";
        /// <summary>Body burning away into embers.</summary>
        public const string DissolveBurn = "dissolve-burn";
        /// <summary>Sparkle burst for picking something up.</summary>
        public const string CollectBurst = "collect-burst";
        // Playtest 4 additions (pixelfx, MIT), exported at 15 fps.
        /// <summary>Ground cracks, rocks and dust (boss slam).</summary>
        public const string Quake = "quake";
        /// <summary>Heavy body landing (boss charge end).</summary>
        public const string HeavyLanding = "heavy-landing";
        /// <summary>Rune circle (boss summon).</summary>
        public const string RuneCircle = "rune-circle";
        /// <summary>Blunt impact (boss rock hits).</summary>
        public const string BluntHit = "blunt-hit";
        /// <summary>Implosion (boss pylon destroyed).</summary>
        public const string Implosion = "implosion";
        /// <summary>Claw marks (goblin melee).</summary>
        public const string ClawSwipe = "claw-swipe";
        /// <summary>Heavy cleave (skeleton sword).</summary>
        public const string HeavyCleave = "heavy-cleave";
        /// <summary>Acid splash (slime attack and death).</summary>
        public const string AcidSplash = "acid-splash";
        /// <summary>Soul rising (skeleton death).</summary>
        public const string SoulRise = "soul-rise";
    }

    /// <summary>
    /// Plays pixelfx sprite-sheet effects. Each sheet is loaded lazily from <c>Resources/PixelFx/&lt;id&gt;</c>
    /// (PNG + Aseprite-style JSON with <c>meta.pixelfx.pivot</c>), cut into 32 PPU point-filtered sprites once,
    /// then played on pooled unlit SpriteRenderers at the JSON frame durations (scaled time, so hit-stop freezes them too).
    /// The pivot of every sheet is the ground point under the character in the source art, so pass feet positions.
    /// Cosmetic and local only: call it from code that already runs on every machine (use <see cref="FXEvents.PixelFx"/>).
    /// </summary>
    public static class PixelFxPlayer
    {
        private const string Folder = "PixelFx/";
        private const float PixelsPerUnit = 32f;
        private const int SortingOrder = 10;
        private const string UnlitShader = "Universal Render Pipeline/2D/Sprite-Unlit-Default";

        // The brightest bursts, drawn translucent under PlayerOptions.ReduceMotion (photosensitivity).
        private static readonly HashSet<string> Flashy = new()
        {
            PixelFxId.CritHit, PixelFxId.DarkExplosion, PixelFxId.SmallExplosion, PixelFxId.MuzzleShotgun, PixelFxId.DashStrike,
        };
        private static readonly Color Dimmed = new(1f, 1f, 1f, 0.35f);

        private static readonly Dictionary<string, PixelFxSheet> Sheets = new();
        private static readonly Stack<PixelFxInstance> Pool = new();
        private static Material _material;
        private static Transform _root;

        /// <summary>
        /// Play effect <paramref name="id"/> once. A non-zero <paramref name="direction"/> mirrors the art when it points
        /// left and tilts it toward the direction; <paramref name="follow"/> parents it so it moves with a body.
        /// With <see cref="PlayerOptions.ReduceMotion"/> the flashiest sheets (crit-hit, explosions, shotgun muzzle,
        /// dash-strike) play dimmed. Returns false if nothing plays (unknown sheet, or no graphics device on a dedicated server).
        /// </summary>
        public static bool Play(string id, Vector2 position, Vector2 direction = default, float scale = 1f, Transform follow = null)
        {
            if (scale <= 0f) return false;
            var sheet = Load(id);
            if (sheet == null) return false;

            var fx = Take();
            var t = fx.transform;
            t.SetParent(follow ? follow : Root, false);
            bool flip = direction.x < -1e-4f;
            float angle = direction.sqrMagnitude > 1e-8f ? Mathf.Atan2(direction.y, Mathf.Abs(direction.x)) * Mathf.Rad2Deg : 0f;
            t.SetPositionAndRotation(new Vector3(position.x, position.y, 0f), Quaternion.Euler(0f, 0f, flip ? -angle : angle));
            t.localScale = new Vector3(flip ? -scale : scale, scale, 1f);
            fx.Play(sheet, PlayerOptions.ReduceMotion && Flashy.Contains(id) ? Dimmed : Color.white);
            return true;
        }

        /// <summary>
        /// Widest horizontal reach of effect <paramref name="id"/> from its pivot, in world units at scale 1
        /// (0 if the sheet is missing). Divide a gameplay radius/range by it to make the art match the hit area.
        /// </summary>
        public static float Radius(string id) => Load(id)?.Radius ?? 0f;

        internal static void Release(PixelFxInstance fx)
        {
            if (!fx) return;
            fx.gameObject.SetActive(false);
            fx.transform.SetParent(Root, false);
            Pool.Push(fx);
        }

        private static Transform Root
        {
            get
            {
                if (!_root) _root = new GameObject("[PixelFx]").transform;
                return _root;
            }
        }

        private static PixelFxInstance Take()
        {
            // Instances die with their scene (the root lives there): skip the dead ones.
            while (Pool.Count > 0)
            {
                var pooled = Pool.Pop();
                if (!pooled) continue;
                pooled.gameObject.SetActive(true);
                return pooled;
            }
            var go = new GameObject("PixelFx");
            go.transform.SetParent(Root, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = Layers.SortFX;
            sr.sortingOrder = SortingOrder;
            if (!_material)
            {
                var shader = Shader.Find(UnlitShader);
                if (shader) _material = new Material(shader) { name = "PixelFx (Unlit)" };
            }
            if (_material) sr.sharedMaterial = _material;
            return go.AddComponent<PixelFxInstance>();
        }

        private static PixelFxSheet Load(string id)
        {
            if (string.IsNullOrEmpty(id) || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
            if (Sheets.TryGetValue(id, out var cached)) return cached;

            PixelFxSheet sheet = null;
            var json = Resources.Load<TextAsset>(Folder + id);
            var texture = Resources.Load<Texture2D>(Folder + id);
            if (json && texture) sheet = Build(JsonUtility.FromJson<SheetJson>(json.text), texture);
            if (sheet == null) Debug.LogWarning($"[PixelFx] Sheet '{id}' missing or empty in Resources/{Folder}");
            Sheets[id] = sheet; // cache misses too, so a bad id warns once
            return sheet;
        }

        private static PixelFxSheet Build(SheetJson data, Texture2D texture)
        {
            if (data?.frames == null || data.frames.Length == 0) return null;
            texture.filterMode = FilterMode.Point;
            var pivot = data.meta?.pixelfx?.pivot;
            float pivotX = pivot is { Length: >= 2 } ? pivot[0] : 0f;
            float pivotY = pivot is { Length: >= 2 } ? pivot[1] : 0f;

            int n = data.frames.Length;
            var sheet = new PixelFxSheet { Frames = new Sprite[n], Seconds = new float[n] };
            float reachPx = 0f;
            for (int i = 0; i < n; i++)
            {
                var f = data.frames[i];
                var r = f.frame;
                var src = f.spriteSourceSize; // where the (trimmed) frame sat in the untrimmed cell, y down
                var rect = new Rect(r.x, texture.height - r.y - r.h, r.w, r.h);
                var spritePivot = new Vector2((pivotX - src.x) / r.w, (src.y + r.h - pivotY) / r.h);
                sheet.Frames[i] = Sprite.Create(texture, rect, spritePivot, PixelsPerUnit, 0, SpriteMeshType.FullRect);
                sheet.Seconds[i] = Mathf.Max(1, f.duration) / 1000f;
                if (r.w > 1 || r.h > 1) reachPx = Mathf.Max(reachPx, Mathf.Abs(src.x - pivotX), Mathf.Abs(src.x + r.w - pivotX));
            }
            sheet.Radius = reachPx / PixelsPerUnit;
            return sheet;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Sheets.Clear();
            Pool.Clear();
            _material = null;
            _root = null;
        }

        // ---- JSON shape (subset of the Aseprite "array" export written by pixelfx) ----
#pragma warning disable CS0649 // assigned by JsonUtility
        [Serializable] private class SheetJson { public FrameJson[] frames; public MetaJson meta; }
        [Serializable] private class FrameJson { public RectJson frame; public RectJson spriteSourceSize; public int duration; }
        [Serializable] private class RectJson { public int x, y, w, h; }
        [Serializable] private class MetaJson { public PixelFxMetaJson pixelfx; }
        [Serializable] private class PixelFxMetaJson { public int[] pivot; }
#pragma warning restore CS0649
    }

    /// <summary>One cut sheet: sprites, per-frame seconds and horizontal reach.</summary>
    internal sealed class PixelFxSheet
    {
        public Sprite[] Frames;
        public float[] Seconds;
        public float Radius;
    }
}
