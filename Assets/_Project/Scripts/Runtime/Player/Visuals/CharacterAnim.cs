using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>Which way the sprite faces (matches the pack's state suffixes).</summary>
    public enum Facing : byte { Front = 0, Back = 1, Left = 2, Right = 3 }

    /// <summary>Animation action (matches the pack's state prefixes).</summary>
    public enum CharacterAction : byte { Idle = 0, Move = 1, Attack = 2, Hit = 3, Death = 4 }

    /// <summary>Pure helpers for the pack's "Action_Facing" Animator states.</summary>
    public static class CharacterAnim
    {
        private static readonly string[,] Names = BuildNames();

        /// <summary>Facing for a direction; horizontal wins ties. Zero vector keeps <paramref name="fallback"/>.</summary>
        public static Facing FromDirection(Vector2 dir, Facing fallback)
        {
            if (dir.sqrMagnitude < 1e-4f) return fallback;
            if (Mathf.Abs(dir.x) >= Mathf.Abs(dir.y)) return dir.x < 0f ? Facing.Left : Facing.Right;
            return dir.y > 0f ? Facing.Back : Facing.Front;
        }

        /// <summary>State name in the pack's controllers, e.g. "Move_Left".</summary>
        public static string StateName(CharacterAction action, Facing facing) => Names[(int)action, (int)facing];

        /// <summary>Which action to show given the current flags (priority: death, hit, attack, move, idle).</summary>
        public static CharacterAction Choose(bool dead, bool hit, bool attacking, bool moving) =>
            dead ? CharacterAction.Death : hit ? CharacterAction.Hit : attacking ? CharacterAction.Attack
            : moving ? CharacterAction.Move : CharacterAction.Idle;

        private static string[,] BuildNames()
        {
            var n = new string[5, 4];
            for (int a = 0; a < 5; a++)
                for (int f = 0; f < 4; f++)
                    n[a, f] = $"{(CharacterAction)a}_{(Facing)f}";
            return n;
        }
    }
}
