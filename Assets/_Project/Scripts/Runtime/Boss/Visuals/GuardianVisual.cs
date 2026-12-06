using LastDescent.Core;
using PrimeTween;
using UnityEngine;

namespace LastDescent.Boss
{
    /// <summary>
    /// Presentation of the Guardian on every machine. Lives on the child object <c>Visual</c> so the art can be
    /// swapped without touching gameplay: replace the SpriteRenderer sprite and Animator controller (the controller
    /// needs states named <c>Idle_/Move_/Attack_/Hit_/Death_</c> + <c>Front/Back/Left/Right</c>, or change the
    /// prefixes below), and adjust the Visual's local scale. Movement is read from the transform delta so no
    /// animation data needs to be networked.
    /// </summary>
    public class GuardianVisual : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer _sprite;
        [SerializeField] private Animator _animator;
        [SerializeField] private Color _tint = new(0.85f, 0.7f, 1f, 1f);
        [SerializeField] private Color _flashColor = Color.white;
        [SerializeField, Min(0f)] private float _flashTime = 0.08f;
        [SerializeField, Min(0f)] private float _moveThreshold = 0.25f;
        [SerializeField, Min(0f)] private float _attackAnimTime = 0.5f;
        [SerializeField, Min(0f)] private float _hitAnimTime = 0.2f;
        [SerializeField] private ParticleSystem _aura;

        [Header("Animator state prefixes")]
        [SerializeField] private string _idle = "Idle_";
        [SerializeField] private string _move = "Move_";
        [SerializeField] private string _attack = "Attack_";
        [SerializeField] private string _hit = "Hit_";
        [SerializeField] private string _death = "Death_";

        private Vector3 _lastPosition;
        private string _facing = "Front";
        private string _current;
        private float _lockedUntil;
        private bool _dead;

        private static Material s_unlit;

        // Playtest 2: the dark-purple Guardian on the lit sprite material vanished in the dark boss room while its
        // (unlit) attacks stayed visible. Draw it unlit so it always reads.
        private void Awake()
        {
            if (!_sprite) return;
            if (!s_unlit)
            {
                var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (shader) s_unlit = new Material(shader);
            }
            if (s_unlit) _sprite.sharedMaterial = s_unlit;
        }

        private void OnEnable()
        {
            _lastPosition = transform.position;
            _dead = false;
            if (_sprite) _sprite.color = _tint;
        }

        private void LateUpdate()
        {
            if (_dead) return;
            Vector3 delta = transform.position - _lastPosition;
            _lastPosition = transform.position;
            float speed = Time.deltaTime > 0f ? delta.magnitude / Time.deltaTime : 0f;
            if (speed > _moveThreshold) _facing = FacingFor(delta);
            if (Time.time < _lockedUntil) return;
            Play((speed > _moveThreshold ? _move : _idle) + _facing);
        }

        /// <summary>Play the attack animation toward <paramref name="direction"/>.</summary>
        public void PlayAttack(Vector2 direction)
        {
            if (_dead) return;
            if (direction.sqrMagnitude > 0.0001f) _facing = FacingFor(direction);
            Play(_attack + _facing, force: true);
            _lockedUntil = Time.time + _attackAnimTime;
        }

        /// <summary>Hurt flash (and a short hit animation if not attacking).</summary>
        public void PlayHit()
        {
            if (_dead) return;
            Flash();
            if (Time.time >= _lockedUntil)
            {
                Play(_hit + _facing, force: true);
                _lockedUntil = Time.time + _hitAnimTime;
            }
        }

        /// <summary>Brief white flash of the sprite (softer under <see cref="PlayerOptions.ReduceMotion"/>).</summary>
        public void Flash()
        {
            if (!_sprite) return;
            StopSpriteTweens();
            _sprite.color = Color.Lerp(_tint, _flashColor, PlayerOptions.FlashStrength);
            Tween.Color(_sprite, _tint, _flashTime * 2f, Ease.OutQuad);
        }

        /// <summary>Glow brighter during an attack windup.</summary>
        public void PlayWindup(float seconds)
        {
            if (!_sprite || _dead) return;
            StopSpriteTweens();
            Tween.Color(_sprite, Color.Lerp(_tint, new Color(1f, 0.25f, 0.3f), 0.6f), Mathf.Max(0.05f, seconds * 0.5f),
                Ease.InOutSine, cycles: 2, cycleMode: CycleMode.Yoyo);
        }

        /// <summary>Death animation then fade out over <paramref name="seconds"/>.</summary>
        public void PlayDeath(float seconds)
        {
            _dead = true;
            Play(_death + _facing, force: true);
            if (_aura) _aura.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (!_sprite) return;
            StopSpriteTweens();
            _deathSequence = Sequence.Create()
                .Chain(Tween.Color(_sprite, Color.white, 0.1f, cycles: 6, cycleMode: CycleMode.Yoyo))
                .Chain(Tween.Alpha(_sprite, 1f, 0f, Mathf.Max(0.1f, seconds - 0.6f), Ease.InQuad));
        }

        /// <summary>Show the body again (scene reset).</summary>
        public void ResetVisual()
        {
            _dead = false;
            _lockedUntil = 0f;
            if (_sprite) { StopSpriteTweens(); _sprite.color = _tint; }
            if (_aura) _aura.Play(true);
        }

        private Sequence _deathSequence;

        // Child tweens of a Sequence cannot be stopped individually (PrimeTween), so stop the sequence first.
        private void StopSpriteTweens()
        {
            _deathSequence.Stop();
            Tween.StopAll(_sprite);
        }

        private void Play(string state, bool force = false)
        {
            if (!_animator || !_animator.runtimeAnimatorController) return;
            if (!force && state == _current) return;
            _current = state;
            _animator.Play(state, 0, 0f);
        }

        private static string FacingFor(Vector2 d)
        {
            if (Mathf.Abs(d.x) > Mathf.Abs(d.y)) return d.x > 0f ? "Right" : "Left";
            return d.y > 0f ? "Back" : "Front";
        }
    }
}
