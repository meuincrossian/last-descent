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
        [Tooltip("Unlit sprite material asset (URP Sprite-Unlit-Default). A referenced asset ships with the build; " +
                 "Shader.Find alone can return a shader that was stripped from the player and draws nothing.")]
        [SerializeField] private Material _unlitMaterial;
        [Header("Sprite-sheet mode (Dungeon Guardian art): 4x4 sheets")]
        [Tooltip("Each sheet is a 4x4 grid. Rows top to bottom: front (down), left, right, back (up); 4 frames per row. " +
                 "With a Walk sheet set, the Animator is not used.")]
        [SerializeField] private Texture2D _walkSheet;
        [SerializeField] private Texture2D _blastSheet;
        [SerializeField] private Texture2D _chargeSheet;
        [SerializeField] private Texture2D _hitSheet;
        [SerializeField] private Texture2D _deathSheet;
        [Tooltip("The RockBlast sheet draws the Guardian about 1.6x smaller than the Walk sheet; scale its frames up " +
                 "so the boss does not shrink while it throws rocks.")]
        [SerializeField, Min(0.1f)] private float _blastSheetScale = 1.6f;
        [Tooltip("World height of one frame (the sprite is centred on this object).")]
        [SerializeField, Min(0.5f)] private float _frameWorldHeight = 4f;
        [SerializeField, Min(1f)] private float _walkFps = 7f;
        [SerializeField, Min(1f)] private float _actionFps = 8f;
        [Tooltip("Speed (units/s) above which an attack is drawn with the Charge frames instead of RockBlast.")]
        [SerializeField, Min(0f)] private float _chargeSpeed = 4f;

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
        private float _speed;
        private Sprite[] _clip;     // sheet mode: frames being played
        private bool _clipLoops;
        private float _clipStart;

        private Sprite[] _walkFrames, _blastFrames, _chargeFrames, _hitFrames, _deathFrames;

        private bool SheetMode => _walkFrames != null && _walkFrames.Length == 16;

        // Cut a 4x4 sheet into 16 sprites, row-major from the top-left (row 0 = front).
        private Sprite[] Slice(Texture2D sheet, float scale = 1f)
        {
            if (!sheet) return null;
            scale = Mathf.Max(0.1f, scale);
            int w = sheet.width / 4, h = sheet.height / 4;
            var frames = new Sprite[16];
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < 4; c++)
                    frames[r * 4 + c] = Sprite.Create(sheet, new Rect(c * w, (3 - r) * h, w, h), new Vector2(0.5f, 0.5f),
                        h / (_frameWorldHeight * scale), 0, SpriteMeshType.FullRect);
            return frames;
        }
        private static Material s_unlit;

        // Playtest 2: the dark-purple Guardian on the lit sprite material vanished in the dark boss room while its
        // (unlit) attacks stayed visible. Draw it unlit so it always reads.
        private void Awake()
        {
            _walkFrames = Slice(_walkSheet);
            _blastFrames = Slice(_blastSheet, _blastSheetScale) ?? _walkFrames;
            _chargeFrames = Slice(_chargeSheet) ?? _blastFrames;
            _hitFrames = Slice(_hitSheet) ?? _walkFrames;
            _deathFrames = Slice(_deathSheet) ?? _hitFrames;
            if (SheetMode && _animator) _animator.enabled = false;
            // Everything on the Objects layer shares order 0 and is Y-sorted; the boss room's floor rune circle
            // sorted in front of the big sheet sprite and hid the boss (playtest 4). Keep it above floor decor.
            if (SheetMode && _sprite) _sprite.sortingOrder = Mathf.Max(_sprite.sortingOrder, 5);
            if (!_sprite) return;
            if (_unlitMaterial) { _sprite.sharedMaterial = _unlitMaterial; return; }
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
            if (_dead) { StepSheet(); return; } // the death clip still plays (holds its last frame)
            Vector3 delta = transform.position - _lastPosition;
            _lastPosition = transform.position;
            float speed = Time.deltaTime > 0f ? delta.magnitude / Time.deltaTime : 0f;
            _speed = speed;
            if (speed > _moveThreshold) _facing = FacingFor(delta);
            if (Time.time < _lockedUntil) { StepSheet(); return; }
            Play((speed > _moveThreshold ? _move : _idle) + _facing);
            StepSheet();
        }

        // Sheet mode: pick the frame for the current clip and facing.
        private void StepSheet()
        {
            if (!SheetMode || !_sprite) return;
            // An attack while dashing reads as the charge.
            if (_clip == _blastFrames && _speed > _chargeSpeed && _chargeFrames != null && _chargeFrames.Length == 16) _clip = _chargeFrames;
            var clip = _clip ?? _walkFrames;
            float fps = clip == _walkFrames ? _walkFps : _actionFps;
            int frame = (int)((Time.time - _clipStart) * fps);
            frame = _clipLoops ? frame % 4 : Mathf.Min(frame, 3);
            if (clip == _walkFrames && _current != null && _current.StartsWith(_idle)) frame = 0;
            int row = _facing switch { "Left" => 1, "Right" => 2, "Back" => 3, _ => 0 };
            var sprite = clip[row * 4 + frame];
            if (sprite) _sprite.sprite = sprite;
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
            if (SheetMode)
            {
                if (!force && state == _current) return;
                _current = state;
                _clipStart = Time.time;
                _clipLoops = state.StartsWith(_move) || state.StartsWith(_idle);
                _clip = state.StartsWith(_attack) ? _blastFrames
                    : state.StartsWith(_hit) ? _hitFrames
                    : state.StartsWith(_death) ? _deathFrames
                    : _walkFrames;
                if (_clip == null || _clip.Length != 16) _clip = _walkFrames;
                StepSheet();
                return;
            }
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
