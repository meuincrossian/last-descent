using UnityEngine;

namespace AncientDungeon.Puzzle
{
    /// <summary>Area message: the room name when the player walks in, or the victory text in the sanctum.</summary>
    public class ZoneMessage : MonoBehaviour
    {
        public enum Kind { Title, Win }

        public Kind kind;
        public Rect area;
        public string text;

        bool _inside, _won;

        void Update()
        {
            // title: someone walked in; win: everyone is inside
            bool any = false, all = TopDownPlayer.All.Count > 0;
            foreach (var p in TopDownPlayer.All)
            {
                bool i = area.Contains(p.transform.position);
                any |= i; all &= i;
            }
            bool inside = kind == Kind.Title ? any : all;
            if (inside && !_inside)
            {
                if (kind == Kind.Title) PuzzleGame.Title(text);
                else if (!_won) { _won = true; PuzzleGame.Title("CHIẾN THẮNG", 4f); PuzzleGame.Toast(text, 8f); }
            }
            _inside = inside;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = kind == Kind.Win ? Color.magenta : Color.cyan;
            Gizmos.DrawWireCube(area.center, area.size);
        }
    }
}
