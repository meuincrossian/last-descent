using System.Collections.Generic;
using UnityEngine;

namespace LastDescent.Enemies
{
    /// <summary>
    /// What a cleared room's pillar sends down the corridor toward the seal core while the
    /// Defender holds it: a weighted pool and a ramping trickle.
    /// </summary>
    [CreateAssetMenu(menuName = "LastDescent/Enemies/Corridor Pressure", fileName = "Pressure_")]
    public class CorridorPressureDefinition : ScriptableObject
    {
        [SerializeField] private List<WaveEntry> _pool = new();
        [SerializeField] private TrickleSettings _trickle = new();

        /// <summary>Weighted pool (Cost is ignored).</summary>
        public IReadOnlyList<WaveEntry> Pool => _pool;
        /// <summary>Timing.</summary>
        public TrickleSettings Trickle => _trickle;
    }
}
