using System;
using UnityEngine;

namespace LastDescent.FX
{
    /// <summary>Pooled particle effects available through <see cref="FXEvents.Spawn"/>.</summary>
    public enum FXType
    {
        HitSpark = 0,
        EnemyDeathPuff = 1,
        DodgeDust = 2,
        GoldSparkle = 3,
        ShardGlow = 4,
        RuneGlyphs = 5,
        DustFall = 6,
        Explosion = 7,
    }

    /// <summary>Style of a floating damage number.</summary>
    public enum DamageNumberKind
    {
        Normal = 0,
        Critical = 1,
        Heal = 2,
        PlayerHurt = 3,
    }

    /// <summary>
    /// Static entry points for visual effects. Any feature can call these without references;
    /// the scene's FX managers (PresentationFX prefab) perform them. All of it is local,
    /// cosmetic presentation: call on every machine that should see it (e.g. from a ClientRpc
    /// or a NetworkVariable callback), never as gameplay logic.
    /// </summary>
    public static class FXEvents
    {
        /// <summary>Raised by <see cref="Spawn"/>. Args: type, position, direction, scale.</summary>
        public static event Action<FXType, Vector2, Vector2, float> SpawnRequested;
        /// <summary>Raised by <see cref="DamageNumber"/>. Args: position, amount, kind.</summary>
        public static event Action<Vector2, float, DamageNumberKind> DamageNumberRequested;
        /// <summary>Raised by <see cref="Tremor"/>. Args: strength 0..1, seconds.</summary>
        public static event Action<float, float> TremorRequested;
        /// <summary>Raised by <see cref="FloatText"/>. Args: position, text, color.</summary>
        public static event Action<Vector2, string, Color> FloatTextRequested;
        /// <summary>
        /// Raised for every <see cref="PixelFx"/> / <see cref="PixelFxRadius"/> request (args: <see cref="PixelFxId"/>, position),
        /// even where nothing is drawn. The audio service plays the matching sound, so effects and sounds stay in step.
        /// </summary>
        public static event Action<string, Vector2> PixelFxRequested;

        /// <summary>Show a short floating label (e.g. "+Shotgun" when an item pops out).</summary>
        public static void FloatText(Vector2 position, string text, Color color) =>
            FloatTextRequested?.Invoke(position, text, color);

        /// <summary>Spawn a pooled particle effect. <paramref name="direction"/> orients directional FX (sparks).</summary>
        public static void Spawn(FXType type, Vector2 position, Vector2 direction = default, float scale = 1f) =>
            SpawnRequested?.Invoke(type, position, direction, scale);

        /// <summary>
        /// Play a pixelfx sprite-sheet effect (<see cref="PixelFxId"/>) at <paramref name="position"/>, the ground point
        /// under the event (e.g. a character's feet). A non-zero <paramref name="direction"/> mirrors/tilts directional art
        /// (slashes, muzzle flashes, sparks); <paramref name="follow"/> makes it move with a body (auras).
        /// Returns false when nothing plays (missing sheet, or no graphics on a dedicated server) so callers can fall back.
        /// </summary>
        public static bool PixelFx(string id, Vector2 position, Vector2 direction = default, float scale = 1f, Transform follow = null)
        {
            PixelFxRequested?.Invoke(id, position);
            return PixelFxPlayer.Play(id, position, direction, scale, follow);
        }

        /// <summary>
        /// Like <see cref="PixelFx"/>, but scaled so the art's horizontal reach equals <paramref name="radius"/> world units
        /// (match a melee range, splash or slam radius).
        /// </summary>
        public static bool PixelFxRadius(string id, Vector2 position, float radius, Vector2 direction = default)
        {
            PixelFxRequested?.Invoke(id, position);
            float reach = PixelFxPlayer.Radius(id);
            return reach > 0f && radius > 0f && PixelFxPlayer.Play(id, position, direction, radius / reach);
        }

        /// <summary>Show a floating number.</summary>
        public static void DamageNumber(Vector2 position, float amount, DamageNumberKind kind = DamageNumberKind.Normal) =>
            DamageNumberRequested?.Invoke(position, amount, kind);

        /// <summary>The dungeon trembles: camera shake + falling dust + light flicker.</summary>
        public static void Tremor(float strength = 0.6f, float seconds = 1.5f) =>
            TremorRequested?.Invoke(Mathf.Clamp01(strength), Mathf.Max(0.1f, seconds));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { SpawnRequested = null; DamageNumberRequested = null; TremorRequested = null; FloatTextRequested = null; PixelFxRequested = null; }
    }
}
