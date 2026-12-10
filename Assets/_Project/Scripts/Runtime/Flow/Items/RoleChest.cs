using LastDescent.Core;
using LastDescent.FX;
using PrimeTween;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Flow
{
    /// <summary>
    /// Chest that drops at the role split. Only the matching role can open it; contents are rolled from
    /// an <see cref="ItemPool"/> on the server when opened and pop out on the floor for the opener to take.
    /// Spawned at runtime by the director (needs NetworkObject + prefab registration).
    /// </summary>
    public class RoleChest : NetworkBehaviour, IInteractable
    {
        [SerializeField] private PlayerRole _role = PlayerRole.Attacker;
        [SerializeField] private ItemPool _pool;
        [Tooltip("Rolled items pop out on the floor as this pickup (empty = handed straight to the opener).")]
        [SerializeField] private LastDescent.Player.ItemPickup _pickupPrefab;
        [SerializeField] private SpriteRenderer _body;
        [SerializeField] private Behaviour _glow;
        [SerializeField, Min(0f)] private float _dropHeight = 4f;
        [SerializeField, Min(0.05f)] private float _dropSeconds = 0.45f;

        private readonly NetworkVariable<bool> _opened = new();

        /// <summary>Role allowed to open it.</summary>
        public PlayerRole Role => _role;
        /// <summary>True once opened.</summary>
        public bool IsOpened => _opened.Value;

        /// <inheritdoc/>
        public string Prompt => _role == PlayerRole.Attacker ? "Open attack chest" : "Open defense chest";

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            _opened.OnValueChanged += OnOpenedChanged;
            ApplyOpened(_opened.Value);
            if (_body && !_opened.Value) Drop();
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn() => _opened.OnValueChanged -= OnOpenedChanged;

        /// <inheritdoc/>
        public bool CanInteract(GameObject interactor) =>
            IsSpawned && !_opened.Value && Interactors.Role(interactor) == _role;

        /// <inheritdoc/>
        public void Interact(GameObject interactor)
        {
            if (!IsServer || !CanInteract(interactor)) return;
            _opened.Value = true;
            if (!_pool) return;
            var items = _pool.Roll(Random.Range(int.MinValue, int.MaxValue));
            int given = ItemSpill.Spill(_pickupPrefab, items, transform.position, interactor);
            if (given == 0) Debug.LogWarning($"[Flow] {name}: nothing came out (empty pool or receiver refused).", this);
        }

        private void Drop()
        {
            var t = _body.transform;
            var rest = t.localPosition;
            t.localPosition = rest + Vector3.up * _dropHeight;
            Tween.LocalPosition(t, rest, _dropSeconds, Ease.InQuad)
                .OnComplete(() =>
                {
                    if (!this) return;
                    Tween.PunchScale(t, new Vector3(0.25f, -0.2f, 0f), 0.3f);
                    GameEvents.RaiseShake(transform.position, 0.25f);
                }, warnIfTargetDestroyed: false); // the chest may be unloaded mid-drop (scene reload, tests)
        }

        private void OnOpenedChanged(bool previous, bool value)
        {
            ApplyOpened(value);
            if (value && _body) Tween.PunchScale(_body.transform, Vector3.one * 0.2f, 0.3f);
            if (value) FXEvents.PixelFx(PixelFxId.CollectBurst, transform.position, default, 1.4f);
        }

        private void ApplyOpened(bool opened)
        {
            if (_glow) _glow.enabled = !opened;
            if (_body) _body.color = opened ? new Color(0.6f, 0.6f, 0.6f, 1f) : Color.white;
        }
    }
}
