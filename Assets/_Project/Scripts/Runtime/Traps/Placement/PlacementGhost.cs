using LastDescent.Core;
using UnityEngine;

namespace LastDescent.Traps
{
    /// <summary>
    /// Local-only placement preview: a cell cursor sized to the trap footprint plus a faded trap sprite,
    /// tinted green (valid) or red (invalid). Created by <see cref="TrapPlacer"/> on the owning human only.
    /// </summary>
    public class PlacementGhost : MonoBehaviour
    {
        private static readonly Color ValidCursor = new(0.45f, 1f, 0.55f, 0.9f);
        private static readonly Color InvalidCursor = new(1f, 0.35f, 0.3f, 0.9f);
        private static readonly Color ValidGhost = new(1f, 1f, 1f, 0.55f);
        private static readonly Color InvalidGhost = new(1f, 0.4f, 0.4f, 0.35f);

        private SpriteRenderer _cursor;
        private SpriteRenderer _ghost;

        /// <summary>Create a hidden ghost using <paramref name="cursorSprite"/> for the cell frame.</summary>
        public static PlacementGhost Create(Sprite cursorSprite)
        {
            var go = new GameObject("TrapPlacementGhost");
            var ghost = go.AddComponent<PlacementGhost>();
            ghost._cursor = NewRenderer(go.transform, "Cursor", cursorSprite, 32000);
            ghost._ghost = NewRenderer(go.transform, "Ghost", null, 31999);
            go.SetActive(false);
            return ghost;
        }

        /// <summary>Show the preview for <paramref name="definition"/> anchored at <paramref name="anchor"/>.</summary>
        public void Show(TrapDefinition definition, Vector2Int anchor, bool valid)
        {
            if (!definition) { Hide(); return; }
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            GridMath.Bounds(definition.Footprint, out var size, out var offset);
            Vector2 center = GridMath.CellCenter(anchor);
            _cursor.transform.position = center + offset;
            _cursor.transform.localScale = new Vector3(size.x, size.y, 1f);
            _cursor.color = valid ? ValidCursor : InvalidCursor;
            _ghost.sprite = definition.GhostSprite;
            _ghost.transform.position = center;
            _ghost.color = valid ? ValidGhost : InvalidGhost;
        }

        /// <summary>Hide the preview.</summary>
        public void Hide()
        {
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        private static SpriteRenderer NewRenderer(Transform parent, string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingLayerName = Layers.SortOverhead;
            sr.sortingOrder = order;
            return sr;
        }
    }
}
