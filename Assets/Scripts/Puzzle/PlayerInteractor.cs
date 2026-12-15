using UnityEngine;
using UnityEngine.InputSystem;

namespace AncientDungeon.Puzzle
{
    /// <summary>On a player: shows "[key] ..." for the nearest usable <see cref="Interactable"/> and uses it.</summary>
    [RequireComponent(typeof(TopDownPlayer))]
    public class PlayerInteractor : MonoBehaviour
    {
        public float radius = 1.4f;   // map 1's interact reach
        public Key key = Key.E;
        public Key altKey = Key.F;
        public string keyLabel = "E";

        /// <summary>Raised on this machine when its player presses the use key on something (sound feedback).</summary>
        public static event System.Action<Interactable> Used;

        /// <summary>Online play: when set, a use is handed to this (sent to the server) instead of happening here.</summary>
        public System.Action<Interactable> SendUse { get; set; }

        TopDownPlayer _player;

        void Awake() => _player = GetComponent<TopDownPlayer>();

        void Update()
        {
            Vector2 me = (Vector2)transform.position + new Vector2(0f, 0.35f);
            // nearest thing this player may use; something only the partner may use just explains itself
            Interactable best = null, theirs = null;
            float bestD = radius, theirD = radius;
            foreach (var it in Interactable.All)
            {
                if (!it.CanInteract) continue;
                float d = Vector2.Distance(me, it.InteractPoint);
                bool mine = it.onlyPlayer < 0 || it.onlyPlayer == _player.playerIndex;
                if (mine && d < bestD) { bestD = d; best = it; }
                if (!mine && d < theirD) { theirD = d; theirs = it; }
            }
            if (!best && theirs)
            {
                PuzzleGame.SetPrompt(_player.playerIndex, theirs.lockedPrompt);
                return;
            }
            PuzzleGame.SetPrompt(_player.playerIndex, best ? $"[{keyLabel}]  {best.prompt}" : null);
            if (best && !_player.Frozen && Pressed())
            {
                Used?.Invoke(best);
                if (SendUse != null) SendUse(best);
                else best.Interact();
            }
        }

        bool Pressed()
        {
            var kb = Keyboard.current;
            return kb != null && (kb[key].wasPressedThisFrame || kb[altKey].wasPressedThisFrame);
        }

        void OnDisable() => PuzzleGame.SetPrompt(_player ? _player.playerIndex : 0, null);
    }
}
