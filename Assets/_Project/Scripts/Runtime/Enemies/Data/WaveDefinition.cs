using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastDescent.Enemies
{
    /// <summary>One weighted choice in a wave or trickle pool.</summary>
    [Serializable]
    public class WaveEntry
    {
        public EnemyDefinition Enemy;
        [Min(0f)] public float Weight = 1f;
        [Tooltip("Budget points this enemy costs (min 1).")]
        [Min(1)] public int Cost = 1;
        [Tooltip("Cap per wave (0 = no cap).")]
        [Min(0)] public int MaxPerWave;

        /// <summary>Cost clamped to at least 1 so composition always terminates.</summary>
        public int EffectiveCost => Math.Max(1, Cost);
    }

    /// <summary>
    /// One wave: a weighted pool and a budget. Each run picks a random, budget-bounded mix
    /// (see <see cref="WaveComposer"/>), so waves differ but stay balanced.
    /// </summary>
    [CreateAssetMenu(menuName = "LastDescent/Enemies/Wave", fileName = "Wave_")]
    public class WaveDefinition : ScriptableObject
    {
        [SerializeField] private List<WaveEntry> _entries = new();
        [SerializeField, Min(1)] private int _budget = 4;
        [Tooltip("Max enemies in this wave (0 = only the budget limits it).")]
        [SerializeField, Min(0)] private int _maxCount = 3;

        /// <summary>Weighted pool.</summary>
        public IReadOnlyList<WaveEntry> Entries => _entries;
        /// <summary>Total cost allowed.</summary>
        public int Budget => _budget;
        /// <summary>Enemy count cap.</summary>
        public int MaxCount => _maxCount;
    }
}
