using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AncientDungeon
{
    /// <summary>Minimal top-down player: 8 directions, no gravity. Two of them can share a keyboard (WASD / arrows).</summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class TopDownPlayer : MonoBehaviour
    {
        /// <summary>Default = Unity's Horizontal/Vertical axes (WASD and arrows both move this player).</summary>
        public enum Controls { Default, WASD, Arrows }

        public float speed = 5f;
        public SpriteRenderer body;
        public Controls controls = Controls.Default;
        [Tooltip("0 = player 1, 1 = player 2 (HUD prompts, camera).")]
        public int playerIndex;

        /// <summary>Every active player.</summary>
        public static readonly List<TopDownPlayer> All = new();
        /// <summary>The first active player (single-player maps).</summary>
        public static TopDownPlayer Current => All.Count > 0 ? All[0] : null;

        /// <summary>This frame's movement input (length ≤ 1).</summary>
        public Vector2 MoveInput => _input;
        /// <summary>While true the player ignores input (traps, cutscenes).</summary>
        public bool Frozen { get; set; }
        public Rigidbody2D Body => _rb;
        /// <summary>
        /// Online play: the move input of a player driven from another machine (null = read this keyboard).
        /// Such a player only mirrors that input (facing, pushing blocks) and never moves its own body.
        /// </summary>
        public System.Func<Vector2> RemoteInput { get; set; }
        /// <summary>True while another machine drives this player (see <see cref="RemoteInput"/>).</summary>
        public bool IsRemote => RemoteInput != null;

        Rigidbody2D _rb;
        Vector2 _input;

        void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _rb.gravityScale = 0f;
            _rb.freezeRotation = true;
        }

        void OnEnable()
        {
            All.Add(this);
            All.Sort((a, b) => a.playerIndex.CompareTo(b.playerIndex));
        }

        void OnDisable() => All.Remove(this);

        void Update()
        {
            _input = Frozen ? Vector2.zero : RemoteInput != null ? RemoteInput() : ReadInput();
            if (_input.sqrMagnitude > 1f) _input.Normalize();
            if (body && Mathf.Abs(_input.x) > 0.01f) body.flipX = _input.x < 0f;
        }

        Vector2 ReadInput()
        {
            var kb = Keyboard.current;
            if (kb == null) return Vector2.zero;
            float K(Key k) => kb[k].isPressed ? 1f : 0f;
            var wasd = new Vector2(K(Key.D) - K(Key.A), K(Key.W) - K(Key.S));
            var arrows = new Vector2(K(Key.RightArrow) - K(Key.LeftArrow), K(Key.UpArrow) - K(Key.DownArrow));
            return controls switch
            {
                Controls.WASD => wasd,
                Controls.Arrows => arrows,
                _ => Vector2.ClampMagnitude(wasd + arrows, 1f),
            };
        }

        void FixedUpdate()
        {
            if (!IsRemote) _rb.linearVelocity = _input * speed;
        }
    }
}
