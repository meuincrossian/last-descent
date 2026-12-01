using System.Collections.Generic;
using LastDescent.Core;

namespace LastDescent.Flow
{
    /// <summary>Team-wide set of collected seal shards, stored as a 4-bit mask (bit i = shard i).</summary>
    public readonly struct ShardInventory
    {
        /// <summary>Number of shards in the Ancient Seal.</summary>
        public const int ShardCount = 4;
        private const byte ResonanceMask = 0b0111;
        private const byte CompleteMask = 0b1111;

        /// <summary>Raw bitmask.</summary>
        public byte Mask { get; }

        /// <summary>Wrap a bitmask (extra bits are dropped).</summary>
        public ShardInventory(byte mask) => Mask = (byte)(mask & CompleteMask);

        /// <summary>True if shard <paramref name="index"/> (0..3) is collected.</summary>
        public bool Has(int index) => index >= 0 && index < ShardCount && (Mask & (1 << index)) != 0;

        /// <summary>A copy with shard <paramref name="index"/> added.</summary>
        public ShardInventory With(int index) =>
            index < 0 || index >= ShardCount ? this : new ShardInventory((byte)(Mask | (1 << index)));

        /// <summary>How many shards are collected.</summary>
        public int Count
        {
            get { int c = 0; for (int i = 0; i < ShardCount; i++) if (Has(i)) c++; return c; }
        }

        /// <summary>Shards I–III are held: the boss gate resonates and opens.</summary>
        public bool HasResonance => (Mask & ResonanceMask) == ResonanceMask;

        /// <summary>All four shards: the Ancient Seal can be assembled.</summary>
        public bool IsComplete => Mask == CompleteMask;

        /// <summary>Indices present in <paramref name="current"/> but not in <paramref name="previous"/>.</summary>
        public static List<int> Added(ShardInventory previous, ShardInventory current)
        {
            var list = new List<int>();
            for (int i = 0; i < ShardCount; i++) if (current.Has(i) && !previous.Has(i)) list.Add(i);
            return list;
        }
    }

    /// <summary>Who may pick up which shard (GDD "Hệ thống Bốn Mảnh Ấn Thạch").</summary>
    public static class ShardRules
    {
        /// <summary>Shard I (Ember) — Room 2 cleared, anyone.</summary>
        public const int Ember = 0;
        /// <summary>Shard II (Arcane) — corridor defense done, Defender.</summary>
        public const int Arcane = 1;
        /// <summary>Shard III (Crimson) — hard room cleared, Attacker.</summary>
        public const int Crimson = 2;
        /// <summary>Shard IV (Abyss) — Guardian defeated, anyone.</summary>
        public const int Abyss = 3;

        /// <summary>Role required to collect shard <paramref name="index"/>; None = anyone.</summary>
        public static PlayerRole RequiredRole(int index) => index switch
        {
            Arcane => PlayerRole.Defender,
            Crimson => PlayerRole.Attacker,
            _ => PlayerRole.None,
        };

        /// <summary>True if a player with <paramref name="role"/> may collect shard <paramref name="index"/>.</summary>
        public static bool CanCollect(int index, PlayerRole role)
        {
            var required = RequiredRole(index);
            return required == PlayerRole.None || required == role;
        }

        /// <summary>
        /// Pick who receives shard <paramref name="index"/>. Prefers the closest living player allowed by
        /// <see cref="CanCollect"/>; if nobody qualifies it falls back to the closest living player so a shard
        /// can never be lost (the team inventory is shared anyway). Returns -1 when nobody is alive.
        /// </summary>
        public static int ChooseCollector(int index, IReadOnlyList<PlayerRole> roles, IReadOnlyList<bool> alive,
            IReadOnlyList<float> distances)
        {
            int best = -1, fallback = -1;
            for (int i = 0; i < roles.Count; i++)
            {
                if (!alive[i]) continue;
                if (fallback < 0 || distances[i] < distances[fallback]) fallback = i;
                if (CanCollect(index, roles[i]) && (best < 0 || distances[i] < distances[best])) best = i;
            }
            return best >= 0 ? best : fallback;
        }
    }
}
