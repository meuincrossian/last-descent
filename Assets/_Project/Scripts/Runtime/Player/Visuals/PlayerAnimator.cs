using LastDescent.Core;
using LastDescent.FX;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>
    /// Decides which pack animation state to play (Idle/Move/Attack/Hit/Death × Front/Back/Left/Right) and hands it
    /// to <see cref="PlayerVisuals"/>. Runs on every machine from data that is already synced: position
    /// (NetworkTransform), attack RPCs (<see cref="AttackController.Attacked"/>) and <see cref="Health"/> events.
    /// NetworkAnimator is not used: the pack controllers have no parameters or transitions, states are played by name.
    /// Also poses the <see cref="HeldWeaponVisual"/> (weapons the sheet does not draw) from the same facing and attacks.
    /// </summary>
    public class PlayerAnimator : MonoBehaviour
    {
        [SerializeField] private PlayerVisuals _visuals;
        [SerializeField] private HeldWeaponVisual _held;
        [Tooltip("Seconds the attack pose is held after an attack.")]
        [SerializeField, Min(0.05f)] private float _attackPoseTime = 0.35f;
        [SerializeField, Min(0.05f)] private float _hitPoseTime = 0.25f;
        [Tooltip("Speed (units/s) above which the character counts as moving.")]
        [SerializeField, Min(0.01f)] private float _moveThreshold = 0.4f;
        [SerializeField] private Color _hitFlash = new(1f, 0.35f, 0.35f, 1f);
        [Tooltip("Scale of the pixelfx dash streak (its strike lands about one dash length ahead at 0.55).")]
        [SerializeField, Min(0f)] private float _dashFxScale = 0.55f;
        [Tooltip("Scale of the pixelfx shield bubble shown when the Defender's armor comes up.")]
        [SerializeField, Min(0f)] private float _armorFxScale = 1.25f;

        private AttackController _attack;
        private PlayerMotor _motor;
        private ArmorSkill _armor;
        private bool _armored;
        private Health _health;
        private Vector2 _lastPos;
        private Vector2 _velocity;
        private Facing _facing = Facing.Front;
        private Vector2 _attackDir;
        private float _attackUntil, _hitUntil;
        private bool _restartAttack;

        private void Awake()
        {
            _attack = GetComponent<AttackController>();
            _motor = GetComponent<PlayerMotor>();
            _armor = GetComponent<ArmorSkill>();
            _health = GetComponent<Health>();
            if (!_visuals) _visuals = GetComponentInChildren<PlayerVisuals>();
            if (!_held) _held = GetComponentInChildren<HeldWeaponVisual>();
            _lastPos = transform.position;
        }

        private void OnEnable()
        {
            if (_attack) _attack.Attacked += OnAttacked;
            if (_motor) _motor.DodgeStarted += OnDodgeStarted;
            if (_health) { _health.Damaged += OnDamaged; _health.Revived += OnRevived; }
        }

        private void OnDisable()
        {
            if (_attack) _attack.Attacked -= OnAttacked;
            if (_motor) _motor.DodgeStarted -= OnDodgeStarted;
            if (_health) { _health.Damaged -= OnDamaged; _health.Revived -= OnRevived; }
        }

        private void OnAttacked(Vector2 dir, WeaponDefinition weapon)
        {
            _attackDir = dir;
            _attackUntil = Time.time + _attackPoseTime;
            _restartAttack = true;
            if (_held) _held.PlayAttack(weapon);
        }

        private void OnDamaged(Health h, DamageInfo info)
        {
            _hitUntil = Time.time + _hitPoseTime;
            if (_visuals) _visuals.Flash(info.IsCritical ? Color.white : _hitFlash, 0.15f);
        }

        private void OnRevived(Health h) => _hitUntil = 0f;

        private void OnDodgeStarted()
        {
            if (_visuals) _visuals.SetGhost(true);
            Vector2 dir = _velocity.sqrMagnitude > 0.01f ? _velocity : _facing switch
            {
                Facing.Left => Vector2.left, Facing.Back => Vector2.up, Facing.Front => Vector2.down, _ => Vector2.right,
            };
            FXEvents.PixelFx(PixelFxId.DashStrike, transform.position, dir, _dashFxScale);
        }

        private void LateUpdate()
        {
            // Defender's Shift: armor state is a synced NetworkVariable, so every machine sees the rising edge.
            bool armored = _armor && _armor.IsActive;
            if (armored && !_armored) FXEvents.PixelFx(PixelFxId.DivineShield, transform.position, default, _armorFxScale, transform);
            _armored = armored;

            if (!_visuals) return;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector2 pos = transform.position;
            _velocity = Vector2.Lerp(_velocity, (pos - _lastPos) / dt, 0.5f);
            _lastPos = pos;

            if (_motor && !_motor.IsDodging) _visuals.SetGhost(false);

            bool dead = _health && !_health.IsAlive;
            bool attacking = Time.time < _attackUntil;
            bool moving = _velocity.magnitude > _moveThreshold;
            Vector2 faceDir = attacking ? _attackDir : moving ? _velocity : Vector2.zero;
            if (!dead) _facing = CharacterAnim.FromDirection(faceDir, _facing);

            var action = CharacterAnim.Choose(dead, Time.time < _hitUntil, attacking, moving);
            _visuals.Show(action, _facing, _restartAttack && action == CharacterAction.Attack);
            _restartAttack = false;
            if (_held) _held.Pose(_facing, attacking ? _attackDir : Vector2.zero, !dead);
        }
    }
}
