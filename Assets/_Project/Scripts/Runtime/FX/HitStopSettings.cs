using UnityEngine;

namespace LastDescent.FX
{
    /// <summary>Tunable hit-stop thresholds (asset).</summary>
    [CreateAssetMenu(menuName = "LastDescent/FX/Hit Stop Settings", fileName = "HitStopSettings")]
    public class HitStopSettings : ScriptableObject
    {
        [SerializeField] private HitStopThresholds _thresholds = HitStopThresholds.Default;

        /// <summary>The thresholds.</summary>
        public HitStopThresholds Thresholds => _thresholds;
    }
}
