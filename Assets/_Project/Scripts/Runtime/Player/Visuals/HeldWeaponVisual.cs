using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>
    /// Shows the active weapon's sprite (<see cref="Core.ItemDefinition.Icon"/>) in the character's hand when the
    /// current character sheet does not already draw it (see <see cref="PlayerVisuals.SheetDrawsWeapon"/>): placed per
    /// facing, rotated toward the aim, drawn behind the body when facing away. Attacks play a code-driven swing (melee)
    /// or recoil kick (ranged) on scaled time, so hit-stop freezes them too.
    /// Runs on every machine: the weapon comes from <see cref="WeaponHolder.ActiveDefinition"/> (synced active slot),
    /// facing and attacks come from <see cref="PlayerAnimator"/>.
    /// </summary>
    public class HeldWeaponVisual : MonoBehaviour
    {
        [Tooltip("Child renderer that draws the weapon; this transform is the hand (pivot of rotation).")]
        [SerializeField] private SpriteRenderer _sprite;
        [SerializeField] private PlayerVisuals _visuals;

        [Header("Hand (local offset from the feet, indexed Front, Back, Left, Right)")]
        [SerializeField] private Vector2[] _hand = { new(-0.3f, 0.55f), new(0.3f, 0.6f), new(-0.2f, 0.55f), new(0.2f, 0.55f) };

        [Header("Icon art (where the hand grips it and which way it points)")]
        [Tooltip("Grip point of melee icons, normalised in the sprite rect (0,0 = bottom-left). Role_Rewards sword crop.")]
        [SerializeField] private Vector2 _meleeGrip = new(0.65f, 0.58f);
        [Tooltip("Direction (degrees, 0 = right) the blade points in melee icons. The sword crop points down-left.")]
        [SerializeField] private float _meleeIconAngle = 225f;
        [Tooltip("Grip point of ranged icons, normalised in the sprite rect. Blaster_Pickup crop.")]
        [SerializeField] private Vector2 _rangedGrip = new(0.4f, 0.44f);
        [Tooltip("Direction (degrees) the barrel points in ranged icons.")]
        [SerializeField] private float _rangedIconAngle;
        [Tooltip("Size of one icon pixel in character pixels (melee icons are drawn at twice the character's detail).")]
        [SerializeField, Min(0.05f)] private float _meleePixelScale = 0.5f;
        [SerializeField, Min(0.05f)] private float _rangedPixelScale = 1f;

        [Header("Motion")]
        [Tooltip("Degrees per second the weapon turns toward a new aim.")]
        [SerializeField, Min(1f)] private float _turnSpeed = 900f;
        [Tooltip("Total arc of a melee swing in degrees.")]
        [SerializeField, Range(10f, 270f)] private float _swingArc = 150f;
        [SerializeField, Min(0.02f)] private float _swingTime = 0.16f;
        [Tooltip("How far a shot pushes the weapon back (world units).")]
        [SerializeField, Min(0f)] private float _recoilDistance = 0.12f;
        [Tooltip("How far a shot tips the barrel up (degrees).")]
        [SerializeField, Min(0f)] private float _recoilKick = 14f;
        [SerializeField, Min(0.02f)] private float _recoilTime = 0.12f;

        private WeaponHolder _holder;
        private WeaponDefinition _shown;
        private bool _ranged;
        private float _angle;
        private float _swingLeft, _recoilLeft;

        private void Awake()
        {
            _holder = GetComponentInParent<WeaponHolder>();
            if (!_visuals) _visuals = transform.parent ? transform.parent.GetComponentInChildren<PlayerVisuals>() : null;
            var body = _visuals ? _visuals.Body : null;
            if (_sprite && body)
            {
                _sprite.sharedMaterial = body.sharedMaterial;
                _sprite.sortingLayerID = body.sortingLayerID;
            }
            if (_sprite) _sprite.enabled = false;
        }

        /// <summary>Start the attack motion for <paramref name="weapon"/> (called on the attack event on every machine).</summary>
        public void PlayAttack(WeaponDefinition weapon)
        {
            if (!weapon) return;
            if (weapon.IsRanged) _recoilLeft = _recoilTime;
            else _swingLeft = _swingTime;
        }

        /// <summary>
        /// Place the weapon for this frame. <paramref name="aim"/> is the attack direction while attacking, zero
        /// otherwise (then it points where the character faces). Hidden when <paramref name="visible"/> is false.
        /// </summary>
        public void Pose(Facing facing, Vector2 aim, bool visible)
        {
            if (!_sprite) return;
            var weapon = _holder ? _holder.ActiveDefinition : null;
            visible &= weapon && weapon.Icon && _visuals && _visuals.Body && !_visuals.SheetDrawsWeapon(weapon);
            _sprite.enabled = visible;
            if (!visible) { _shown = null; return; }
            if (weapon != _shown) Equip(weapon);

            if (aim.sqrMagnitude < 1e-4f) aim = FacingDirection(facing);
            aim.Normalize();
            bool mirrored = aim.x < 0f;
            float sign = mirrored ? -1f : 1f;
            float dt = Time.deltaTime; // scaled: hit-stop slows / freezes the motion

            float target = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
            Vector2 offset = Vector2.zero;
            if (_swingLeft > 0f)
            {
                _swingLeft = Mathf.Max(0f, _swingLeft - dt);
                _angle = target + sign * SwingOffset(1f - _swingLeft / _swingTime, _swingArc);
            }
            else
            {
                float k = 0f;
                if (_recoilLeft > 0f)
                {
                    _recoilLeft = Mathf.Max(0f, _recoilLeft - dt);
                    k = Kick(_recoilLeft / _recoilTime);
                }
                _angle = k > 0f ? target + sign * _recoilKick * k : Mathf.MoveTowardsAngle(_angle, target, _turnSpeed * dt);
                offset = -aim * (_recoilDistance * k);
            }

            float iconAngle = _ranged ? _rangedIconAngle : _meleeIconAngle;
            transform.localPosition = _hand[(int)facing] + offset;
            transform.localRotation = Quaternion.Euler(0f, 0f, PivotRotation(_angle, iconAngle, mirrored));
            var s = transform.localScale;
            s.y = Mathf.Abs(s.y) * sign;
            transform.localScale = s;

            var body = _visuals.Body;
            _sprite.sortingOrder = body.sortingOrder + (facing == Facing.Back ? -1 : 1);
            var c = _sprite.color;
            c.a = body.color.a; // follow the dodge ghost
            _sprite.color = c;
        }

        private void Equip(WeaponDefinition weapon)
        {
            _shown = weapon;
            _ranged = weapon.IsRanged;
            _swingLeft = _recoilLeft = 0f;
            var icon = weapon.Icon;
            _sprite.sprite = icon;

            // Draw icon pixels at a fixed size relative to the character's pixels, whatever the icon's import PPU.
            var body = _visuals.Body;
            float charPixel = body && body.sprite ? body.transform.lossyScale.x / body.sprite.pixelsPerUnit : 2.6f / 72f;
            float scale = (_ranged ? _rangedPixelScale : _meleePixelScale) * charPixel * icon.pixelsPerUnit;
            transform.localScale = new Vector3(scale, scale, 1f);

            // Put the grip on this transform (the hand).
            Vector2 grip = _ranged ? _rangedGrip : _meleeGrip;
            Vector2 gripLocal = (Vector2.Scale(grip, icon.rect.size) - icon.pivot) / icon.pixelsPerUnit;
            _sprite.transform.localPosition = -gripLocal;
        }

        private static Vector2 FacingDirection(Facing facing) => facing switch
        {
            Facing.Left => Vector2.left, Facing.Back => Vector2.up, Facing.Front => Vector2.down, _ => Vector2.right,
        };

        /// <summary>
        /// Z rotation of the hand so an icon whose art points at <paramref name="iconDegrees"/> points at
        /// <paramref name="aimDegrees"/>. <paramref name="mirrored"/> = the hand is flipped vertically (aiming left).
        /// </summary>
        public static float PivotRotation(float aimDegrees, float iconDegrees, bool mirrored) =>
            mirrored ? aimDegrees + iconDegrees : aimDegrees - iconDegrees;

        /// <summary>Swing angle relative to the aim: from +arc/2 to -arc/2, fast start (ease-out). <paramref name="progress"/> 0..1.</summary>
        public static float SwingOffset(float progress, float arcDegrees)
        {
            float p = Mathf.Clamp01(progress);
            float eased = 1f - (1f - p) * (1f - p);
            return Mathf.Lerp(arcDegrees * 0.5f, -arcDegrees * 0.5f, eased);
        }

        /// <summary>Recoil strength 1..0 from the remaining fraction of the recoil time (sharp hit, smooth settle).</summary>
        public static float Kick(float remaining01)
        {
            float r = Mathf.Clamp01(remaining01);
            return r * r;
        }
    }
}
