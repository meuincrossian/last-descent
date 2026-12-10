using UnityEngine;
using UnityEngine.Rendering;

namespace AncientDungeon
{
    /// <summary>
    /// Sets the SortingGroup order from the object's Y position so that lower objects
    /// draw on top. The sort point is this transform's position (for props: the line
    /// that splits the blocking lower half from the walk-behind upper half; for the
    /// player: the feet).
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(SortingGroup))]
    public class YSortOrder : MonoBehaviour
    {
        const float Precision = 100f;

        [Tooltip("Update every frame (enable for moving objects such as the player).")]
        public bool dynamic;

        SortingGroup group;

        void OnEnable()
        {
            group = GetComponent<SortingGroup>();
            Apply();
        }

        void LateUpdate()
        {
            if (dynamic || !Application.isPlaying)
                Apply();
        }

        public void Apply()
        {
            if (group == null)
                return;
            int order = -Mathf.RoundToInt(transform.position.y * Precision);
            if (group.sortingOrder != order)
                group.sortingOrder = order;
        }
    }
}
