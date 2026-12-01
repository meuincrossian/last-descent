using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>
    /// Lobby skin sheet (Hunter_A / Hunter_B): 3 columns × 4 rows of 72 px frames; rows from the top are
    /// Front, Back, Left, Right; column 1 is the standing pose, columns 0-1-2-1 make the walk cycle.
    /// The texture is imported as one sprite, so frames are cut at runtime with <see cref="Sprite.Create(Texture2D, Rect, Vector2, float)"/>.
    /// </summary>
    public sealed class HunterSkinSheet
    {
        /// <summary>Columns in the sheet.</summary>
        public const int Columns = 3;
        /// <summary>Rows in the sheet.</summary>
        public const int Rows = 4;

        private static readonly int[] WalkCycle = { 0, 1, 2, 1 };
        private readonly Sprite[,] _frames = new Sprite[Rows, Columns];

        /// <summary>Slice <paramref name="texture"/>. Pivot matches the pack's character frames (feet).</summary>
        public HunterSkinSheet(Texture2D texture, float pixelsPerUnit, Vector2 pivot)
        {
            int w = texture.width / Columns, h = texture.height / Rows;
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Columns; c++)
                {
                    var rect = new Rect(c * w, texture.height - (r + 1) * h, w, h);
                    var s = Sprite.Create(texture, rect, pivot, pixelsPerUnit, 0, SpriteMeshType.FullRect);
                    s.name = $"{texture.name}_{(Facing)r}_{c}";
                    _frames[r, c] = s;
                }
        }

        /// <summary>Frame for a pose. <paramref name="walkFrame"/> &lt; 0 = standing.</summary>
        public Sprite Get(Facing facing, int walkFrame)
        {
            int col = walkFrame < 0 ? 1 : WalkCycle[walkFrame % WalkCycle.Length];
            return _frames[(int)facing, col];
        }
    }
}
