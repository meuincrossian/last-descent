using System.Collections.Generic;
using UnityEngine;

namespace LastDescent.Enemies
{
    /// <summary>A room fight: a list of waves spawned one after another.</summary>
    [CreateAssetMenu(menuName = "LastDescent/Enemies/Encounter", fileName = "Encounter_")]
    public class EncounterDefinition : ScriptableObject
    {
        [SerializeField] private EnemyTier _tier = EnemyTier.Easy;
        [SerializeField] private List<WaveDefinition> _waves = new();
        [Tooltip("Seconds after ServerBegin before the first wave.")]
        [SerializeField, Min(0f)] private float _firstWaveDelay = 0.8f;
        [Tooltip("Seconds between a wave being (mostly) cleared and the next one.")]
        [SerializeField, Min(0f)] private float _delayBetweenWaves = 2.5f;
        [Tooltip("Next wave starts once this many (or fewer) enemies are still alive.")]
        [SerializeField, Min(0)] private int _nextWaveAtAlive;

        /// <summary>Difficulty tier.</summary>
        public EnemyTier Tier => _tier;
        /// <summary>Waves in order.</summary>
        public IReadOnlyList<WaveDefinition> Waves => _waves;
        /// <summary>Delay before wave 1.</summary>
        public float FirstWaveDelay => _firstWaveDelay;
        /// <summary>Delay between waves.</summary>
        public float DelayBetweenWaves => _delayBetweenWaves;
        /// <summary>Alive threshold for the next wave.</summary>
        public int NextWaveAtAlive => _nextWaveAtAlive;
    }
}
