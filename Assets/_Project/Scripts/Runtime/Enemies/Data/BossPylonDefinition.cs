using System.Collections.Generic;
using UnityEngine;

namespace LastDescent.Enemies
{
    /// <summary>
    /// Endless trickle for a boss-room pylon. The Boss feature raises the pressure level at
    /// runtime (<see cref="EnemySpawnPillar.SetPressure"/>): shorter interval, bigger bursts.
    /// </summary>
    [CreateAssetMenu(menuName = "LastDescent/Enemies/Boss Pylon", fileName = "BossPylon_")]
    public class BossPylonDefinition : ScriptableObject
    {
        [SerializeField] private List<WaveEntry> _pool = new();
        [Tooltip("Level-0 timing. TotalCount is ignored (endless); StartDelay = first spawn (GDD: 10 s).")]
        [SerializeField] private TrickleSettings _trickle = new() { TotalCount = -1, StartDelay = 10f, StartInterval = 9f, MinBurst = 1, MaxBurst = 1, MaxAlive = 3 };
        [Tooltip("Interval multiplier per pressure level (0.7 = 30% faster each level).")]
        [SerializeField, Range(0.2f, 1f)] private float _intervalScalePerLevel = 0.7f;
        [SerializeField, Min(0)] private int _burstPerLevel = 1;
        [SerializeField, Min(0)] private int _maxAlivePerLevel = 2;

        /// <summary>Weighted pool.</summary>
        public IReadOnlyList<WaveEntry> Pool => _pool;
        /// <summary>Base timing.</summary>
        public TrickleSettings Trickle => _trickle;
        /// <summary>Interval multiplier per level.</summary>
        public float IntervalScalePerLevel => _intervalScalePerLevel;
        /// <summary>Extra burst per level.</summary>
        public int BurstPerLevel => _burstPerLevel;
        /// <summary>Extra alive cap per level.</summary>
        public int MaxAlivePerLevel => _maxAlivePerLevel;
    }
}
