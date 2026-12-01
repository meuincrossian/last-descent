using System;
using System.Collections.Generic;
using LastDescent.Core;

namespace LastDescent.Boss
{
    /// <summary>Selection data of one boss attack (implemented by <see cref="BossAttack"/>; tests use fakes).</summary>
    public interface IAttackOption
    {
        /// <summary>Relative chance among ready attacks.</summary>
        float Weight { get; }
        /// <summary>Seconds before this attack may be picked again.</summary>
        float Cooldown { get; }
        /// <summary>First phase (1 or 2) in which it is used.</summary>
        int MinPhase { get; }
        /// <summary>Only picked when the target is at least this far.</summary>
        float MinRange { get; }
        /// <summary>Only picked when the target is at most this far.</summary>
        float MaxRange { get; }
    }

    /// <summary>
    /// Weighted random choice of the next boss attack, honouring per-attack cooldowns, phase and range.
    /// Pure C# with an injected <see cref="Random"/> so it is deterministic in tests.
    /// </summary>
    public sealed class AttackSelector
    {
        private readonly IReadOnlyList<IAttackOption> _options;
        private readonly float[] _readyAt;
        private readonly List<int> _eligible = new();

        /// <summary>Create a selector over <paramref name="options"/>. Every attack starts ready.</summary>
        public AttackSelector(IReadOnlyList<IAttackOption> options)
        {
            _options = options ?? Array.Empty<IAttackOption>();
            _readyAt = new float[_options.Count];
        }

        /// <summary>Number of attacks.</summary>
        public int Count => _options.Count;

        /// <summary>True if attack <paramref name="index"/> is off cooldown at <paramref name="now"/>.</summary>
        public bool IsReady(int index, float now) => now >= _readyAt[index];

        /// <summary>Time at which attack <paramref name="index"/> is ready again.</summary>
        public float ReadyAt(int index) => _readyAt[index];

        /// <summary>
        /// Pick an attack index, or -1 if nothing is eligible.
        /// <paramref name="cooldownScale"/> shortens/lengthens cooldowns started by <see cref="MarkUsed"/> (phase 2, enrage).
        /// <paramref name="extraFilter"/> can veto an index (e.g. "no pylons left").
        /// </summary>
        public int Pick(float now, int phase, float distance, Random rng, Func<int, bool> extraFilter = null)
        {
            _eligible.Clear();
            for (int i = 0; i < _options.Count; i++)
            {
                var o = _options[i];
                if (o == null || o.Weight <= 0f) continue;
                if (!IsReady(i, now) || phase < o.MinPhase) continue;
                if (distance < o.MinRange || distance > o.MaxRange) continue;
                if (extraFilter != null && !extraFilter(i)) continue;
                _eligible.Add(i);
            }
            if (_eligible.Count == 0) return -1;
            return WeightedRandom.Pick(_eligible, i => _options[i].Weight, rng);
        }

        /// <summary>Start the cooldown of attack <paramref name="index"/>.</summary>
        public void MarkUsed(int index, float now, float cooldownScale = 1f) =>
            _readyAt[index] = now + _options[index].Cooldown * Math.Max(0f, cooldownScale);

        /// <summary>Make every attack ready.</summary>
        public void ResetCooldowns() => Array.Clear(_readyAt, 0, _readyAt.Length);
    }
}
