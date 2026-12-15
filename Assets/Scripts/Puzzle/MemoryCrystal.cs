namespace AncientDungeon.Puzzle
{
    /// <summary>Touch the crystal to (re)start the memory sequence.</summary>
    public class MemoryCrystal : Interactable
    {
        public MemoryPuzzle puzzle;

        public override bool CanInteract => puzzle && !puzzle.IsActive && !puzzle.Busy;
        public override void Interact() => puzzle.Begin();
    }
}
