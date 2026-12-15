using System.Collections.Generic;
using UnityEngine;

namespace AncientDungeon.Puzzle
{
    /// <summary>Something the player uses with the interact key (E). <see cref="PlayerInteractor"/> picks the nearest one.</summary>
    public abstract class Interactable : PuzzleSignal
    {
        public static readonly List<Interactable> All = new();

        public string prompt = "Tương tác";
        [Tooltip("Point the distance is measured to, relative to the pivot (bottom of the cell).")]
        public Vector2 interactOffset = new(0f, 0.5f);

        public Vector2 InteractPoint => (Vector2)transform.position + interactOffset;
        public virtual bool CanInteract => true;

        [Tooltip("-1: anyone. 0/1: only that player (playerIndex) can use it; the other sees lockedPrompt.")]
        public int onlyPlayer = -1;
        public string lockedPrompt = "Không dùng được";

        protected virtual void OnEnable() => All.Add(this);
        protected virtual void OnDisable() => All.Remove(this);

        public abstract void Interact();
    }
}
