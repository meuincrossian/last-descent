using UnityEngine;

namespace AncientDungeon
{
    /// <summary>Minimal test player: WASD / arrows, 8 directions, no gravity.</summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class TopDownPlayer : MonoBehaviour
    {
        public float speed = 5f;
        public SpriteRenderer body;

        Rigidbody2D _rb;
        Vector2 _input;

        void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _rb.gravityScale = 0f;
            _rb.freezeRotation = true;
        }

        void Update()
        {
            _input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            if (_input.sqrMagnitude > 1f) _input.Normalize();
            if (body && Mathf.Abs(_input.x) > 0.01f) body.flipX = _input.x < 0f;
        }

        void FixedUpdate() => _rb.linearVelocity = _input * speed;
    }
}
