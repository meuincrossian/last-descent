using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace LastDescent.AttackerSceneTest
{
    [RequireComponent(typeof(SpriteRenderer), typeof(Rigidbody2D))]
    public sealed class AttackerMovement : MonoBehaviour
    {
        [SerializeField] private Texture2D idleSheet;
        [SerializeField] private Texture2D walkSheet;
        [SerializeField, Min(0f)] private float speed = 2.6f;

        private SpriteRenderer spriteRenderer;
        private Rigidbody2D body;
        private Vector2 input;
        private Sprite[,] idleFrames;
        private Sprite[,] walkFrames;
        private float elapsed;
        private int direction;
        private bool walking;

        public void SetSheets(Texture2D idle, Texture2D walk)
        {
            idleSheet = idle;
            walkSheet = walk;
        }

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            body = GetComponent<Rigidbody2D>();
            if (idleSheet == null || walkSheet == null)
            {
                Debug.LogError("Assign the Idle and Walk sheets before entering Play Mode.", this);
                enabled = false;
                return;
            }

            idleFrames = Slice(idleSheet, 4);
            walkFrames = Slice(walkSheet, 6);
            spriteRenderer.sprite = idleFrames[0, 0];
        }

        private void Update()
        {
            input = ReadMovement();
            bool moving = input != Vector2.zero;
            if (moving)
            {
                int nextDirection = Mathf.Abs(input.x) > Mathf.Abs(input.y)
                    ? (input.x < 0f ? 2 : 3)
                    : (input.y < 0f ? 0 : 1);
                if (direction != nextDirection)
                    elapsed = 0f;
                direction = nextDirection;
            }

            if (walking != moving)
                elapsed = 0f;
            walking = moving;

            Sprite[,] frames = walking ? walkFrames : idleFrames;
            float fps = walking ? 10f : 6f;
            int frameIndex = Mathf.Min(Mathf.FloorToInt(elapsed * fps), frames.GetLength(1) - 1);
            spriteRenderer.sprite = frames[direction, frameIndex];
            elapsed = (elapsed + Time.deltaTime) % (frames.GetLength(1) / fps);
        }

        private void FixedUpdate()
        {
            Vector2 velocity = input.normalized * speed;
#if UNITY_6000_0_OR_NEWER
            body.linearVelocity = velocity;
#else
            body.velocity = velocity;
#endif
        }

        private static Vector2 ReadMovement()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return Vector2.zero;
            return new Vector2(
                Axis(keyboard.aKey.isPressed, keyboard.dKey.isPressed),
                Axis(keyboard.sKey.isPressed, keyboard.wKey.isPressed));
#elif ENABLE_LEGACY_INPUT_MANAGER
            return new Vector2(
                Axis(Input.GetKey(KeyCode.A), Input.GetKey(KeyCode.D)),
                Axis(Input.GetKey(KeyCode.S), Input.GetKey(KeyCode.W)));
#else
            return Vector2.zero;
#endif
        }

        private static int Axis(bool negative, bool positive)
        {
            return (positive ? 1 : 0) - (negative ? 1 : 0);
        }

        public static Sprite[,] Slice(Texture2D sheet, int count)
        {
            const int size = 48;
            var frames = new Sprite[4, count];
            for (int row = 0; row < 4; row++)
            {
                for (int col = 0; col < count; col++)
                {
                    var rect = new Rect(col * size, (3 - row) * size, size, size);
                    frames[row, col] = Sprite.Create(sheet, rect, new Vector2(.5f, 8f / 48f),
                        size, 0, SpriteMeshType.FullRect);
                }
            }
            return frames;
        }

        private void OnDestroy()
        {
            Release(idleFrames);
            Release(walkFrames);
        }

        private static void Release(Sprite[,] frames)
        {
            if (frames == null)
                return;
            foreach (Sprite sprite in frames)
                Destroy(sprite);
        }
    }
}
