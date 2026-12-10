using UnityEngine;
using UnityEngine.Rendering;

namespace LastDescent.Traps
{
    /// <summary>
    /// Sets the SortingGroup order from Y once (traps do not move), so lower objects draw on top.
    /// Same rule as the art pack's YSortOrder (order = −y × 100).
    /// </summary>
    [RequireComponent(typeof(SortingGroup))]
    public class TrapYSort : MonoBehaviour
    {
        private void Start() => GetComponent<SortingGroup>().sortingOrder = -Mathf.RoundToInt(transform.position.y * 100f);
    }
}
