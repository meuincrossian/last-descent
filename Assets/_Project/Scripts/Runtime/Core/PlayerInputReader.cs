using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LastDescent.Core
{
    /// <summary>
    /// Reads the Input System actions (LastDescent.inputactions) for the local player and
    /// exposes them as an <see cref="IPlayerIntent"/>. The network player enables it only
    /// on the owner machine. Uses a per-instance copy of the asset so two local readers never share state.
    /// </summary>
    public class PlayerInputReader : MonoBehaviour, IPlayerIntent
    {
        [SerializeField] private InputActionAsset _actions;
        [Tooltip("Camera used to convert the mouse to world space. Defaults to Camera.main.")]
        [SerializeField] private Camera _camera;

        private InputActionAsset _instance;
        private InputAction _move, _point, _aim, _fire;

        /// <inheritdoc/>
        public Vector2 Move => _move != null ? Vector2.ClampMagnitude(_move.ReadValue<Vector2>(), 1f) : Vector2.zero;
        /// <inheritdoc/>
        public bool FireHeld => _fire != null && _fire.IsPressed();
        /// <inheritdoc/>
        public Vector2 PointerWorld
        {
            get
            {
                var cam = _camera ? _camera : Camera.main;
                if (!cam || _point == null) return transform.position;
                Vector2 stick = _aim.ReadValue<Vector2>();
                if (stick.sqrMagnitude > 0.04f) return (Vector2)transform.position + stick * 4f;
                Vector3 screen = _point.ReadValue<Vector2>();
                screen.z = -cam.transform.position.z;
                return cam.ScreenToWorldPoint(screen);
            }
        }

        /// <inheritdoc/>
        public event Action DodgePressed, GrenadePressed, SwapWeaponPressed, InteractPressed,
            UsePotionPressed, GiftGoldPressed, SendSupplyPressed, PrimaryPressed, SecondaryPressed;
        /// <inheritdoc/>
        public event Action<int> SlotSelected, SlotCycled, PingPressed;
        /// <summary>Pause pressed (handled by flow/UI, not part of <see cref="IPlayerIntent"/>).</summary>
        public event Action PausePressed;
        /// <summary>F1 pressed: toggle the debug overlay.</summary>
        public event Action ToggleDebugPressed;

        private void Awake()
        {
            if (!_actions) { Debug.LogError($"{name}: PlayerInputReader has no InputActionAsset.", this); enabled = false; return; }
            _instance = Instantiate(_actions);
            var map = _instance.FindActionMap("Player", true);
            _move = map.FindAction("Move", true);
            _point = map.FindAction("Point", true);
            _aim = map.FindAction("Aim", true);
            _fire = map.FindAction("Fire", true);

            Bind(map, "Dodge", () => DodgePressed?.Invoke());
            Bind(map, "Grenade", () => GrenadePressed?.Invoke());
            Bind(map, "SwapWeapon", () => SwapWeaponPressed?.Invoke());
            Bind(map, "Interact", () => InteractPressed?.Invoke());
            Bind(map, "UsePotion", () => UsePotionPressed?.Invoke());
            Bind(map, "GiftGold", () => GiftGoldPressed?.Invoke());
            Bind(map, "SendSupply", () => SendSupplyPressed?.Invoke());
            Bind(map, "Fire", () => PrimaryPressed?.Invoke());
            Bind(map, "AltFire", () => SecondaryPressed?.Invoke());
            Bind(map, "Pause", () => PausePressed?.Invoke());
            Bind(map, "ToggleDebug", () => ToggleDebugPressed?.Invoke());

            map.FindAction("SelectSlot", true).performed += c =>
            {
                int slot = Mathf.RoundToInt(c.ReadValue<float>());
                if (slot > 0) SlotSelected?.Invoke(slot);
            };
            map.FindAction("CycleSlot", true).performed += c =>
            {
                float v = c.ReadValue<float>();
                if (Mathf.Abs(v) > 0.01f) SlotCycled?.Invoke(v > 0f ? -1 : 1);
            };
            map.FindAction("Ping", true).performed += c =>
            {
                int ping = Mathf.RoundToInt(c.ReadValue<float>());
                if (ping > 0) PingPressed?.Invoke(ping);
            };
        }

        private static void Bind(InputActionMap map, string action, Action callback) =>
            map.FindAction(action, true).performed += _ => callback();

        private void OnEnable()
        {
            _instance?.Enable();
            // PERF-01: with an OS input method on (Vietnamese Telex/VNI, CJK...), letter keys go to the IME
            // composition first (Telex uses W, S, A, D as tone/vowel keys), so the Input System sees W/A/S/D drop
            // and come back while held: WASD movement stutters, arrow keys (never composed) stay smooth.
            // Gameplay has no text entry, so composition is off while the player has control. Not restored on
            // disable: a text field turns it back on itself when focused (TMP_InputField does).
            Keyboard.current?.SetIMEEnabled(false);
        }
        private void OnDisable() => _instance?.Disable();

        private void OnDestroy()
        {
            if (_instance) Destroy(_instance);
        }
    }
}
