using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AncientDungeon.Puzzle
{
    /// <summary>
    /// Trapped floor: every cell of the area except the hidden safe path fires spikes and
    /// sends the player back to the checkpoint. The path is drawn on a map in another room.
    /// </summary>
    public class SpikeMaze : MonoBehaviour
    {
        public Vector2Int min, size;
        public Vector2Int[] safeCells = new Vector2Int[0];
        public Vector2 checkpoint;
        public Sprite spikeSprite;
        public float freezeTime = 0.6f;
        [Tooltip("How far (in tiles) the feet may stray off a safe tile before the spikes fire.")]
        public float grace = 0.3f;

        HashSet<Vector2Int> _safe;
        SpriteRenderer _spike;
        readonly HashSet<TopDownPlayer> _busy = new();

        void Awake()
        {
            _safe = new HashSet<Vector2Int>(safeCells);
            var go = new GameObject("SpikeFx");
            go.transform.SetParent(transform, false);
            _spike = go.AddComponent<SpriteRenderer>();
            _spike.sprite = spikeSprite;
            _spike.sortingLayerName = MapLayers.SortFloor;
            _spike.sortingOrder = 6;
            _spike.enabled = false;
        }

        void Update()
        {
            foreach (var p in TopDownPlayer.All)
            {
                if (_busy.Contains(p) || p.IsRemote) continue;   // online: each machine traps only the player it drives
                Vector2 feet = (Vector2)p.transform.position + new Vector2(0f, 0.15f);
                var c = new Vector2Int(Mathf.FloorToInt(feet.x), Mathf.FloorToInt(feet.y));
                if (c.x < min.x || c.y < min.y || c.x >= min.x + size.x || c.y >= min.y + size.y) continue;
                if (!_safe.Contains(c) && !NearSafe(feet)) StartCoroutine(Trap(p, c));
            }
        }

        /// <summary>
        /// A little grace at the edges: feet that stray up to <see cref="grace"/> off a safe tile do not fire spikes,
        /// so walking down the 1-tile path never trips a trap by a pixel. Rows of spikes are a full tile apart,
        /// so the grace never lets anyone cut a corner.
        /// </summary>
        bool NearSafe(Vector2 feet)
        {
            foreach (var o in Offsets)
            {
                var q = feet + o * grace;
                if (_safe.Contains(new Vector2Int(Mathf.FloorToInt(q.x), Mathf.FloorToInt(q.y)))) return true;
            }
            return false;
        }
        static readonly Vector2[] Offsets = { Vector2.left, Vector2.right, Vector2.up, Vector2.down };

        IEnumerator Trap(TopDownPlayer p, Vector2Int cell)
        {
            _busy.Add(p);
            p.Frozen = true;
            if (p.Body) p.Body.linearVelocity = Vector2.zero;
            _spike.transform.position = new Vector3(cell.x + 0.5f, cell.y + 0.5f, 0f);
            _spike.enabled = true;
            if (p.body) p.body.color = new Color(1f, 0.45f, 0.45f);
            PuzzleGame.Toast("Spike trap! Back to the start of the corridor.", 2.5f);
            yield return new WaitForSeconds(freezeTime);
            if (p.Body) p.Body.position = checkpoint;
            p.transform.position = checkpoint;
            if (p.body) p.body.color = Color.white;
            _spike.enabled = false;
            p.Frozen = false;
            yield return new WaitForSeconds(0.2f);
            _busy.Remove(p);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1, 0, 0, 0.3f);
            Gizmos.DrawCube(new Vector3(min.x + size.x / 2f, min.y + size.y / 2f), new Vector3(size.x, size.y, 0));
            Gizmos.color = new Color(0, 1, 0, 0.6f);
            foreach (var c in safeCells) Gizmos.DrawCube(new Vector3(c.x + 0.5f, c.y + 0.5f), new Vector3(0.9f, 0.9f, 0));
        }
    }
}
