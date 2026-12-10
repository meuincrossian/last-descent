using System.Collections;
using UnityEngine;

namespace AncientDungeon
{
    /// <summary>Iron gate (3 tiles tall). Closing swaps sprites top→bottom and enables the blocker.</summary>
    public class DoorController : MonoBehaviour
    {
        public int roomId;
        public int corridorId;
        public bool isBoss;
        public string side;

        public SpriteRenderer[] cells = new SpriteRenderer[3];
        public Sprite[] openSprites = new Sprite[3];
        public Sprite[] closedSprites = new Sprite[3];
        public BoxCollider2D blocker;
        public float stepDelay = 0.06f;

        [SerializeField] bool startClosed;
        public bool IsClosed { get; private set; }

        void Awake() => Apply(startClosed);

        public void SetClosed(bool closed, bool animate = true)
        {
            if (closed == IsClosed) return;
            StopAllCoroutines();
            if (animate && isActiveAndEnabled) StartCoroutine(Animate(closed));
            else Apply(closed);
        }

        IEnumerator Animate(bool closed)
        {
            IsClosed = closed;
            blocker.enabled = closed;
            for (int i = 0; i < cells.Length; i++)
            {
                int k = closed ? i : cells.Length - 1 - i;
                cells[k].sprite = closed ? closedSprites[k] : openSprites[k];
                yield return new WaitForSeconds(stepDelay);
            }
        }

        void Apply(bool closed)
        {
            IsClosed = closed;
            if (blocker) blocker.enabled = closed;
            for (int i = 0; i < cells.Length; i++)
                if (cells[i]) cells[i].sprite = closed ? closedSprites[i] : openSprites[i];
        }

        /// <summary>Editor-time initial state (used by the map builder).</summary>
        public void SetInitial(bool closed)
        {
            startClosed = closed;
            Apply(closed);
        }
    }
}
