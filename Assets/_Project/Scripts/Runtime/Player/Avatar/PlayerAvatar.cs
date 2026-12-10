using System;
using LastDescent.Core;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>
    /// Root of the player character (human or bot). Registers in <see cref="PlayerRegistry"/>, owns the
    /// synced role / control / bot flags and decides which <see cref="IPlayerIntent"/> drives the character:
    /// a human uses <see cref="PlayerInputReader"/> on the owner machine; the bot supplies its own
    /// <see cref="IPlayerIntent"/> component (or calls <see cref="SetIntent"/>).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Health), typeof(Wallet), typeof(StatusEffects))]
    public class PlayerAvatar : NetworkBehaviour, IPlayerAvatar
    {
        [Tooltip("Spawn as the AI teammate (or call MarkAsBot before NetworkObject.Spawn).")]
        [SerializeField] private bool _isBot;
        [SerializeField] private PlayerInputReader _inputReader;

        private readonly NetworkVariable<PlayerRole> _role = new();
        private readonly NetworkVariable<bool> _controlEnabled = new(true);
        private readonly NetworkVariable<bool> _botFlag = new();
        private readonly NetworkVariable<byte> _lobbySkin = new();

        private Health _health;
        private Wallet _wallet;
        private StatusEffects _status;
        private Rigidbody2D _body;
        private NetworkTransform _netTransform;
        private IPlayerIntent _intent;

        /// <inheritdoc/>
        public Health Health => _health;
        /// <inheritdoc/>
        public Wallet Wallet => _wallet;
        /// <summary>Slow/root/stun on this player.</summary>
        public StatusEffects Status => _status;
        /// <inheritdoc/>
        public PlayerRole Role => _role.Value;
        /// <inheritdoc/>
        public bool IsBot => IsSpawned ? _botFlag.Value : _isBot;
        /// <summary>0 = Hunter_A skin, 1 = Hunter_B skin (before the role split).</summary>
        public int LobbySkin => _lobbySkin.Value;
        /// <summary>Control is enabled by the server (cutscenes and Flow can turn it off).</summary>
        public bool ControlEnabled => _controlEnabled.Value;
        /// <summary>True when the player may move and attack right now.</summary>
        public bool CanAct => ControlEnabled && _health && _health.IsAlive && !(_status && _status.IsStunned);
        /// <summary>True on the machine that drives this character (owner human, or the server for the bot).</summary>
        public bool IsDriver => IsSpawned && IsOwner;

        /// <summary>The intent driving this character on the driver machine (null elsewhere).</summary>
        public IPlayerIntent Intent
        {
            get
            {
                if (_intent == null && IsDriver) ResolveIntent();
                return _intent;
            }
        }

        /// <summary>Raised on the driver machine when the intent source changes. Args: old, new.</summary>
        public event Action<IPlayerIntent, IPlayerIntent> IntentChanged;
        /// <summary>Raised on every machine when the role changes.</summary>
        public event Action<PlayerRole> RoleChanged;
        /// <summary>Raised on every machine when control is toggled by the server.</summary>
        public event Action<bool> ControlChanged;

        private void Awake()
        {
            _health = GetComponent<Health>();
            _wallet = GetComponent<Wallet>();
            _status = GetComponent<StatusEffects>();
            _body = GetComponent<Rigidbody2D>();
            _netTransform = GetComponent<NetworkTransform>();
            if (!_inputReader) _inputReader = GetComponent<PlayerInputReader>();
            if (_inputReader) _inputReader.enabled = false;
        }

        /// <summary>Server, before <c>NetworkObject.Spawn()</c>: this avatar is the AI teammate.</summary>
        public void MarkAsBot()
        {
            _isBot = true;
            if (IsSpawned && IsServer) _botFlag.Value = true;
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                _botFlag.Value = _isBot;
                _lobbySkin.Value = (byte)(PlayerRegistry.All.Count % 2);
            }
            _role.OnValueChanged += OnRoleChanged;
            _controlEnabled.OnValueChanged += OnControlChanged;
            _health.Revived += OnRevived;
            PlayerRegistry.Register(this);

            if (IsOwner && !IsBot && _inputReader) _inputReader.enabled = true;
            if (IsDriver) ResolveIntent();
            if (IsOwner && !IsBot) GameEvents.RaiseLocalPlayerSpawned(gameObject);
            if (_role.Value != PlayerRole.None) OnRoleChanged(PlayerRole.None, _role.Value);
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            _role.OnValueChanged -= OnRoleChanged;
            _controlEnabled.OnValueChanged -= OnControlChanged;
            _health.Revived -= OnRevived;
            PlayerRegistry.Unregister(this);
            if (_inputReader) _inputReader.enabled = false;
            SetIntent(null);
        }

        /// <summary>
        /// Driver machine: choose who drives this character. Pass null to stop.
        /// The bot calls this with its brain component (or just adds an enabled IPlayerIntent component).
        /// </summary>
        public void SetIntent(IPlayerIntent intent)
        {
            if (ReferenceEquals(intent, _intent)) return;
            var old = _intent;
            _intent = intent;
            IntentChanged?.Invoke(old, intent);
        }

        private void ResolveIntent()
        {
            if (!IsBot) { if (_inputReader) SetIntent(_inputReader); return; }
            foreach (var mb in GetComponents<MonoBehaviour>())
            {
                if (mb is IPlayerIntent intent && mb.enabled && !(mb is PlayerInputReader)) { SetIntent(intent); return; }
            }
        }

        /// <inheritdoc/>
        public void ServerAssignRole(PlayerRole role)
        {
            if (!IsServer) return;
            _role.Value = role;
        }

        /// <inheritdoc/>
        public void ServerTeleport(Vector2 position)
        {
            if (!IsServer) return;
            TeleportOwnerRpc(position);
        }

        /// <inheritdoc/>
        public void ServerSetControlEnabled(bool enabled)
        {
            if (!IsServer) return;
            _controlEnabled.Value = enabled;
        }

        [Rpc(SendTo.Owner)]
        private void TeleportOwnerRpc(Vector2 position)
        {
            if (_body) { _body.position = position; _body.linearVelocity = Vector2.zero; }
            if (_netTransform && _netTransform.CanCommitToTransform)
                _netTransform.Teleport(position, transform.rotation, transform.localScale);
            else transform.position = position;
        }

        private void OnRoleChanged(PlayerRole previous, PlayerRole role)
        {
            RoleChanged?.Invoke(role);
            GameEvents.RaiseRoleAssigned(gameObject, role);
        }

        private void OnControlChanged(bool previous, bool value)
        {
            if (!value && IsOwner && _body) _body.linearVelocity = Vector2.zero;
            ControlChanged?.Invoke(value);
        }

        private void OnRevived(Health h)
        {
            if (IsServer && _status) _status.Clear();
        }
    }
}
