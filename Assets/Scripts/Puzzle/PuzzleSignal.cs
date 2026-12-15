using System;
using UnityEngine;

namespace AncientDungeon.Puzzle
{
    /// <summary>
    /// Anything a puzzle can be wired to: a plate being held, a lever pulled, a lock solved.
    /// Doors, orbs and groups listen to <see cref="Changed"/>.
    /// </summary>
    public abstract class PuzzleSignal : MonoBehaviour
    {
        [Tooltip("Name other puzzle pieces use to find this signal (set by the map builder).")]
        public string id;

        public bool IsActive { get; private set; }
        public event Action<PuzzleSignal> Changed;

        protected void SetActive(bool value)
        {
            if (value == IsActive) return;
            IsActive = value;
            Changed?.Invoke(this);
        }

        /// <summary>Online client: take the state the server decided (raises <see cref="Changed"/> like a local change).</summary>
        public void ApplyServerState(bool value) => SetActive(value);
    }
}
