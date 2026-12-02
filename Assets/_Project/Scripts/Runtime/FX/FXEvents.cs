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

        /// <summary>Show a short floating label (e.g. "+Shotgun" when an item pops out).</summary>
        public static void FloatText(Vector2 position, string text, Color color) =>
            FloatTextRequested?.Invoke(position, text, color);

        /// <summary>Spawn a pooled particle effect. <paramref name="direction"/> orients directional FX (sparks).</summary>
        public static void Spawn(FXType type, Vector2 position, Vector2 direction = default, float scale = 1f) =>
            SpawnRequested?.Invoke(type, position, direction, scale);

        /// <summary>Show a floating number.</summary>
        public static void DamageNumber(Vector2 position, float amount, DamageNumberKind kind = DamageNumberKind.Normal) =>
            DamageNumberRequested?.Invoke(position, amount, kind);

        /// <summary>The dungeon trembles: camera shake + falling dust + light flicker.</summary>
        public static void Tremor(float strength = 0.6f, float seconds = 1.5f) =>
            TremorRequested?.Invoke(Mathf.Clamp01(strength), Mathf.Max(0.1f, seconds));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { SpawnRequested = null; DamageNumberRequested = null; TremorRequested = null; FloatTextRequested = null; }
    }
}
