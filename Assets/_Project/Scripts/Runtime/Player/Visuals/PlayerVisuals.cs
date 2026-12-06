using LastDescent.Core;
using PrimeTween;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>
    /// Owns the character's look. Before the role split it shows the lobby Hunter skin (Hunter_A for the first
    /// player, Hunter_B for the second) by cutting frames from the sheet; after the split it switches to the pack's
    /// Animator controllers: Attacker (sword) / Attacker_Blaster (holding a gun) for the Knight, Defender for the Engineer.
    /// <see cref="PlayerAnimator"/> tells it what to show through <see cref="Show"/>.
    /// </summary>
    public class PlayerVisuals : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer _renderer;
        [SerializeField] private Animator _animator;

        [Header("Lobby skins")]
        [SerializeField] private Texture2D _hunterA;
        [SerializeField] private Texture2D _hunterB;
        [SerializeField] private float _hunterPixelsPerUnit = 72f;
        [SerializeField] private Vector2 _hunterPivot = new(0.5f, 1f / 6f);
        [SerializeField, Min(1f)] private float _hunterWalkFps = 8f;

        [Header("Role looks (pack controllers)")]
        [SerializeField] private RuntimeAnimatorController _attackerSword;
        [SerializeField] private RuntimeAnimatorController _attackerBlaster;
        [SerializeField] private RuntimeAnimatorController _defender;

        private PlayerAvatar _avatar;
        private WeaponHolder _holder;
        private HunterSkinSheet _hunter;
        private int _hunterIndex = -1;
        private CharacterAction _action;
        private Facing _facing;
        private float _walkClock;
        private Color _baseColor = Color.white;

        /// <summary>True while the lobby skin is used.</summary>
        public bool UsesHunterSkin => _avatar == null || _avatar.Role == PlayerRole.None;

        private void Awake()
        {
            _avatar = GetComponentInParent<PlayerAvatar>();
            _holder = GetComponentInParent<WeaponHolder>();
            if (_renderer) _baseColor = _renderer.color;
        }

        private void OnEnable()
        {
            if (_avatar) _avatar.RoleChanged += OnLookInputsChanged;
            if (_holder) _holder.WeaponsChanged += OnWeaponsChanged;
        }

        private void OnDisable()
        {
            if (_avatar) _avatar.RoleChanged -= OnLookInputsChanged;
            if (_holder) _holder.WeaponsChanged -= OnWeaponsChanged;
        }

        private void Start() => RefreshLook();

        private void OnWeaponsChanged() => RefreshLook();
        private void OnLookInputsChanged(PlayerRole role) => RefreshLook();

        /// <summary>Pick the skin / controller that matches the role and held weapon.</summary>
        public void RefreshLook()
        {
            if (!_renderer) return;
            if (UsesHunterSkin)
            {
                if (_animator) _animator.enabled = false;
                int index = _avatar && _avatar.IsSpawned ? _avatar.LobbySkin : 0;
                if (_hunter == null || index != _hunterIndex)
                {
                    var tex = index == 0 ? _hunterA : _hunterB;
                    if (!tex) tex = _hunterA ? _hunterA : _hunterB;
                    _hunter = tex ? new HunterSkinSheet(tex, _hunterPixelsPerUnit, _hunterPivot) : null;
                    _hunterIndex = index;
                }
                ApplyHunterFrame();
                return;
            }

            var controller = PickController();
            if (!_animator || !controller) return;
            _animator.enabled = true;
            if (_animator.runtimeAnimatorController != controller)
            {
                _animator.runtimeAnimatorController = controller;
                _animator.Play(CharacterAnim.StateName(_action, _facing), 0, 0f);
            }
        }

        private RuntimeAnimatorController PickController()
        {
            if (_avatar.Role == PlayerRole.Defender) return _defender;
            bool gun = _holder && _holder.ActiveDefinition && _holder.ActiveDefinition.IsRanged;
            return gun && _attackerBlaster ? _attackerBlaster : _attackerSword;
        }

        /// <summary>Show an action/facing. <paramref name="restart"/> replays it from the start (repeated attacks).</summary>
        public void Show(CharacterAction action, Facing facing, bool restart)
        {
            bool changed = action != _action || facing != _facing;
            _action = action;
            _facing = facing;
            if (UsesHunterSkin) { ApplyHunterFrame(); return; }
            if (!_animator || !_animator.enabled || !_animator.runtimeAnimatorController) return;
            if (changed || restart) _animator.Play(CharacterAnim.StateName(action, facing), 0, 0f);
        }

        /// <summary>White/red flash when hit (works with both skins); softer under <see cref="PlayerOptions.ReduceMotion"/>.</summary>
        public void Flash(Color color, float duration)
        {
            if (!_renderer) return;
            Tween.StopAll(_renderer);
            _renderer.color = Color.Lerp(_baseColor, color, PlayerOptions.FlashStrength);
            Tween.Color(_renderer, _baseColor, duration);
        }

        /// <summary>Make the sprite semi-transparent (dodge roll).</summary>
        public void SetGhost(bool ghost)
        {
            if (!_renderer) return;
            var c = _renderer.color;
            c.a = ghost ? 0.5f : _baseColor.a;
            _renderer.color = c;
        }

        private void Update()
        {
            if (!UsesHunterSkin) return;
            if (_avatar && _avatar.IsSpawned && (_hunter == null || _avatar.LobbySkin != _hunterIndex)) RefreshLook();
            if (_hunter == null) return;
            _walkClock = _action == CharacterAction.Move ? _walkClock + Time.deltaTime * _hunterWalkFps : 0f;
            ApplyHunterFrame();
        }

        private void ApplyHunterFrame()
        {
            if (_hunter == null || !_renderer) return;
            int frame = _action == CharacterAction.Move ? Mathf.FloorToInt(_walkClock) : -1;
            _renderer.sprite = _hunter.Get(_facing, frame);
            // The lobby sheet has no death frames: lie the sprite down instead.
            _renderer.transform.localRotation = Quaternion.Euler(0f, 0f, _action == CharacterAction.Death ? 90f : 0f);
        }
    }
}
