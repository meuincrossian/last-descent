using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AncientDungeon.Puzzle
{
    /// <summary>
    /// Sokoban-style block: keep walking into it for a moment and it slides exactly one tile,
    /// if the tile behind it is free. Pivot = bottom of its cell.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class PushBlock : MonoBehaviour
    {
        static readonly List<PushBlock> All = new();

        public string group;
        public float pushDelay = 0.18f;
        public float moveTime = 0.16f;

        Rigidbody2D _rb;
        Collider2D _col;
        Vector2 _home, _pushDir, _goal;   // _goal: where the block is, or is sliding to
        float _pushT;
        bool _moving;

        public Vector2 Center => (Vector2)transform.position + new Vector2(0f, 0.5f);

        void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _rb.bodyType = RigidbodyType2D.Kinematic;
            _col = GetComponent<Collider2D>();
            _home = transform.position;
            _goal = _home;
        }

        /// <summary>Whole tiles from the block's home to where it is (or is sliding to).</summary>
        public Vector2Int Offset => Vector2Int.RoundToInt(_goal - _home);

        /// <summary>Online client: slide to <paramref name="offset"/> tiles from home, as the server's block did.</summary>
        public void ShowOffset(Vector2Int offset)
        {
            var to = _home + (Vector2)offset;
            if (to == _goal) return;
            _goal = to;
            StopAllCoroutines();
            StartCoroutine(Slide(to));
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Update()
        {
            if (_moving || !PuzzleGame.IsAuthority) return;   // online client: blocks move when the server's do
            foreach (var p in TopDownPlayer.All)
                if (CheckPush(p)) return;
            _pushT = 0;
        }

        /// <summary>True while this player leans into the block (it slides once leaned long enough).</summary>
        bool CheckPush(TopDownPlayer p)
        {
            Vector2 inp = p.MoveInput, d;
            if (Mathf.Abs(inp.x) > 0.5f && Mathf.Abs(inp.x) >= Mathf.Abs(inp.y)) d = new Vector2(Mathf.Sign(inp.x), 0);
            else if (Mathf.Abs(inp.y) > 0.5f) d = new Vector2(0, Mathf.Sign(inp.y));
            else return false;

            Vector2 delta = Center - ((Vector2)p.transform.position + new Vector2(0f, 0.3f));
            float along = Vector2.Dot(delta, d);
            float side = Mathf.Abs(d.x != 0 ? delta.y : delta.x);
            if (along > 0.3f && along < 1.0f && side < 0.55f)
            {
                if (d != _pushDir) { _pushDir = d; _pushT = 0; }
                _pushT += Time.deltaTime;
                if (_pushT >= pushDelay) { _pushT = 0; TryMove(d); }
                return true;
            }
            return false;
        }

        bool TryMove(Vector2 d)
        {
            Vector2 target = Center + d;
            foreach (var h in Physics2D.OverlapBoxAll(target, new Vector2(0.8f, 0.8f), 0f, MapLayers.MovementBlockers))
            {
                if (h == _col || h.isTrigger) continue;
                return false;
            }
            _goal = (Vector2)transform.position + d;
            StartCoroutine(Slide(_goal));
            return true;
        }

        IEnumerator Slide(Vector2 to)
        {
            _moving = true;
            Vector2 from = transform.position;
            for (float t = 0; t < moveTime; t += Time.fixedDeltaTime)
            {
                _rb.MovePosition(Vector2.Lerp(from, to, t / moveTime));
                yield return new WaitForFixedUpdate();
            }
            _rb.MovePosition(to);
            yield return new WaitForFixedUpdate();
            _moving = false;
        }

        public void ResetToHome()
        {
            StopAllCoroutines();
            _moving = false;
            _goal = _home;
            _rb.position = _home;
            transform.position = _home;
        }

        public static void ResetGroup(string g)
        {
            foreach (var b in All) if (b.group == g) b.ResetToHome();
        }
    }
}
