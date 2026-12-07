using LastDescent.Core;
using UnityEngine;

namespace LastDescent.Traps
{
    /// <summary>
    /// Local-only placement preview: a cell cursor sized to the trap footprint plus a faded trap sprite,
    /// tinted green (valid) or red (invalid), and the 8 cells around the Defender on the ground (the 3 front
    /// cells it may build on are bright, the other 5 dim). Created by <see cref="TrapPlacer"/> on the owning human only.
    /// </summary>
    public class PlacementGhost : MonoBehaviour
    {
        private static readonly Color ValidCursor = new(0.45f, 1f, 0.55f, 0.9f);
        private static readonly Color InvalidCursor = new(1f, 0.35f, 0.3f, 0.9f);
        private static readonly Color ValidGhost = new(1f, 1f, 1f, 0.55f);
        private static readonly Color InvalidGhost = new(1f, 0.4f, 0.4f, 0.35f);
        private static readonly Color FrontCell = new(1f, 0.95f, 0.6f, 0.85f);
        private static readonly Color OtherCell = new(1f, 1f, 1f, 0.18f);
        // Ground layer, just under the guide trail (Floor 50+): visible on the floor, under characters and traps' tops.
        private const int CellOrder = 49;

        private static Sprite s_cell;
        private SpriteRenderer _cursor;
        private SpriteRenderer _ghost;
        private readonly SpriteRenderer[] _cells = new SpriteRenderer[8];

        /// <summary>Create a hidden ghost using <paramref name="cursorSprite"/> for the cell frame.</summary>
        public static PlacementGhost Create(Sprite cursorSprite)
        {
            var go = new GameObject("TrapPlacementGhost");
            var ghost = go.AddComponent<PlacementGhost>();
            ghost._cursor = NewRenderer(go.transform, "Cursor", cursorSprite, 32000);
            ghost._ghost = NewRenderer(go.transform, "Ghost", null, 31999);
            if (!s_cell) s_cell = MakeCell();
            for (int i = 0; i < ghost._cells.Length; i++)
            {
                ghost._cells[i] = NewRenderer(go.transform, "ReachCell", s_cell, CellOrder);
                ghost._cells[i].sortingLayerName = Layers.SortFloor;
            }
            go.SetActive(false);
            return ghost;
        }

        /// <summary>
        /// Show the preview for <paramref name="definition"/> anchored at <paramref name="anchor"/>, and the 8 cells
        /// around <paramref name="defenderCell"/> (the Defender's cell) with the 3 front cells of 8-way direction
        /// <paramref name="facing"/> (see <see cref="GridMath.Neighbours"/>) highlighted.
        /// </summary>
        public void Show(TrapDefinition definition, Vector2Int anchor, bool valid, Vector2Int defenderCell, int facing)
        {
            if (!definition) { Hide(); return; }
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            for (int i = 0; i < _cells.Length; i++)
            {
                var cell = defenderCell + GridMath.Neighbours[i];
                _cells[i].transform.position = GridMath.CellCenter(cell);
                _cells[i].color = GridMath.IsFrontCell(defenderCell, facing, cell) ? FrontCell : OtherCell;
            }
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

        // One-cell (1 world unit, 32 px at 32 PPU) square: soft fill with a brighter 2 px rim, 1 px transparent gap.
        private static Sprite MakeCell()
        {
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int edge = Mathf.Min(Mathf.Min(x, y), Mathf.Min(size - 1 - x, size - 1 - y));
                byte a = edge == 0 ? (byte)0 : edge <= 2 ? (byte)255 : (byte)90;
                px[y * size + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }
    }
}
