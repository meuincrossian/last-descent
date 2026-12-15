namespace AncientDungeon.Puzzle
{
    /// <summary>Active once the player carries at least <see cref="count"/> orbs.</summary>
    public class OrbCountSignal : PuzzleSignal
    {
        public int count = 4;

        void Start()
        {
            if (PuzzleGame.Instance) PuzzleGame.Instance.OrbsChanged += Refresh;
            Refresh();
        }

        void OnDestroy() { if (PuzzleGame.Instance) PuzzleGame.Instance.OrbsChanged -= Refresh; }

        void Refresh() => SetActive(PuzzleGame.Instance && PuzzleGame.Instance.OrbCount >= count);
    }
}
