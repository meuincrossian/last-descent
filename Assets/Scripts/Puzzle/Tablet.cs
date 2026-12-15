using UnityEngine;

namespace AncientDungeon.Puzzle
{
    /// <summary>Stone stele with a hint; read it with E.</summary>
    public class Tablet : Interactable
    {
        [TextArea(2, 6)] public string text;

        public override void Interact() => PuzzleGame.Toast(text, 8f);
    }
}
