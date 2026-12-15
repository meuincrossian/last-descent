using AncientDungeon;
using AncientDungeon.Puzzle;
using LastDescent.Core;
using LastDescent.Net;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LastDescent.Maya
{
    /// <summary>
    /// Networks one of the two in-scene puzzle players of the Maya Temple (PuzzleDungeon): "Player 1" is the host's,
    /// "Player 2" the guest's (the server hands it over when the guest's scene is ready, <see cref="MayaTempleNet"/>, and
    /// takes it back if they drop, so a rejoining guest continues where P2 stands).
    /// The machine that controls a player moves it with the game's normal keys (WASD or arrows, E/Space to use) and
    /// NetworkTransform (owner authority) carries the position, like the main game's player. Its move input is synced too,
    /// so the server's puzzle sees it lean on push blocks. Every other copy is a kinematic mirror.
    /// Uses (E) go to the server (<see cref="MayaTempleNet.ServerUse"/>), except steles, which are read on this machine only.
    /// While someone controls it (P1 always, P2 while a guest is connected) it is in <see cref="PlayerRegistry"/>, so the
    /// host's match screens show the usual waiting / teammate-disconnected panel when the guest drops.
    /// Without a network session it does nothing (local two-player game).
    /// </summary>
    [RequireComponent(typeof(TopDownPlayer), typeof(PlayerInteractor))]
    public class MayaPlayerNet : NetworkBehaviour, IPlayerAvatar
    {
        // A jump longer than this in one frame is a teleport (spike trap back to its checkpoint), not a walk.
        private const float TeleportDistance = 3f;

        private static readonly MayaPlayerNet[] s_players = new MayaPlayerNet[2];

        private readonly NetworkVariable<Vector2> _move = new(Vector2.zero,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<bool> _taken = new();

        private TopDownPlayer _player;
        private PlayerInteractor _interactor;
        private Rigidbody2D _body;
        private NetworkTransform _netTransform;
        private bool _registered;
        private int _mode = -1; // -1 not set up, 0 mirrored (driven elsewhere), 1 driven by this machine
        private Vector3 _lastPosition;

        /// <summary>The networked player with this index (0 = host's P1, 1 = guest's P2), or null.</summary>
        public static MayaPlayerNet Of(int index) => index >= 0 && index < s_players.Length ? s_players[index] : null;

        /// <summary>Every machine: a guest's machine (not the server) owns and drives this player.</summary>
        public bool IsGuestControlled => IsSpawned && OwnerClientId != NetworkManager.ServerClientId;

        /// <inheritdoc/>
        public Health Health => null;
        /// <inheritdoc/>
        public Wallet Wallet => null;
        /// <inheritdoc/>
        public PlayerRole Role => PlayerRole.None;
        /// <inheritdoc/>
        public bool IsBot => false;

        private void Awake()
        {
            _player = GetComponent<TopDownPlayer>();
            _interactor = GetComponent<PlayerInteractor>();
            _body = GetComponent<Rigidbody2D>();
            _netTransform = GetComponent<NetworkTransform>();
            var nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm && nm.IsListening) SetDriven(false); // nobody drives it until the network says who
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            if (Index >= 0) s_players[Index] = this;
            _taken.OnValueChanged += OnTakenChanged;
            // P2 must survive its guest dropping (ownership goes back to the server) so a rejoin finds it in place.
            if (IsServer) NetworkObject.DontDestroyWithOwner = true;
            OnTakenChanged(false, _taken.Value);
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            _taken.OnValueChanged -= OnTakenChanged;
            if (_registered) { _registered = false; PlayerRegistry.Unregister(this); }
            if (Index >= 0 && s_players[Index] == this) s_players[Index] = null;
        }

        private int Index => _player.playerIndex >= 0 && _player.playerIndex < s_players.Length ? _player.playerIndex : -1;

        private void Update()
        {
            if (!IsSpawned) return;
            if (IsServer) _taken.Value = _player.playerIndex == 0 || NetworkManager.ConnectedClientsIds.Count > 1;

            bool driven = IsOwner && _player.playerIndex == PuzzleGame.LocalPlayer;
            if ((driven ? 1 : 0) != _mode) SetDriven(driven);
            if (driven) _move.Value = _player.MoveInput;            // NetworkVariable ignores equal values
            else if (IsOwner) _move.Value = Vector2.zero;            // server holding P2 for a guest who left
        }

        private void LateUpdate()
        {
            if (_mode != 1) return;
            Vector3 position = transform.position;
            // Spike trap: the owner put the player back at the checkpoint; the partner should see a jump, not a slide.
            if ((position - _lastPosition).sqrMagnitude > TeleportDistance * TeleportDistance
                && _netTransform && _netTransform.CanCommitToTransform)
                _netTransform.Teleport(position, transform.rotation, transform.localScale);
            _lastPosition = position;
        }

        private void SetDriven(bool driven)
        {
            _mode = driven ? 1 : 0;
            _player.RemoteInput = driven ? null : RemoteMove;
            _interactor.enabled = driven;
            if (driven)
            {
                _player.controls = TopDownPlayer.Controls.Default; // WASD or arrows, like the rest of the game
                _interactor.key = Key.E;
                _interactor.altKey = Key.Space;
                _interactor.keyLabel = "E";
                _interactor.SendUse = Use;
            }
            _body.bodyType = driven ? RigidbodyType2D.Dynamic : RigidbodyType2D.Kinematic;
            _body.interpolation = driven ? RigidbodyInterpolation2D.Interpolate : RigidbodyInterpolation2D.None;
            _body.linearVelocity = Vector2.zero;
            _lastPosition = transform.position;
        }

        private Vector2 RemoteMove() => IsSpawned && _taken.Value ? _move.Value : Vector2.zero;

        private void OnTakenChanged(bool previous, bool taken)
        {
            if (taken == _registered) return;
            _registered = taken;
            if (taken) PlayerRegistry.Register(this);
            else PlayerRegistry.Unregister(this);
        }

        // ---------------- Uses ----------------

        // The local player pressed E: steles are read here, everything else is asked of the server.
        private void Use(Interactable it)
        {
            var net = MayaTempleNet.Instance;
            if (!net) return;
            if (it is Tablet) { MayaTempleNet.UseLocally(it); return; }
            int index = net.IndexOf(it);
            if (index >= 0) UseRpc(index);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void UseRpc(int index)
        {
            var net = MayaTempleNet.Instance;
            if (net) net.ServerUse(_player, index, _interactor.radius);
        }

        // ---------------- Ownership ----------------

        /// <summary>
        /// Server: let <paramref name="clientId"/> control this player if the server holds it, or if it is held by that same
        /// player's older connection (reconnected before the old one timed out; the old connection is then dropped).
        /// </summary>
        public void ServerGiveTo(ulong clientId)
        {
            if (!IsServer || clientId == NetworkManager.ServerClientId || OwnerClientId == clientId) return;
            ulong holder = OwnerClientId;
            if (holder != NetworkManager.ServerClientId)
            {
                var boot = NetworkManager.GetComponent<NetworkBootstrap>();
                if (!boot || !boot.TryFindOlderConnection(clientId, out ulong older) || older != holder) return;
            }
            NetworkObject.ChangeOwnership(clientId);
            if (holder != NetworkManager.ServerClientId) NetworkManager.DisconnectClient(holder);
        }

        // ---------------- IPlayerAvatar (the puzzle map has no roles, cutscenes or respawns) ----------------

        /// <summary>Ignored: the puzzle map has no roles.</summary>
        public void ServerAssignRole(PlayerRole role) { }
        /// <summary>Ignored: the puzzle map never moves players from the server.</summary>
        public void ServerTeleport(Vector2 position) { }
        /// <summary>Ignored: the puzzle map has no cutscenes.</summary>
        public void ServerSetControlEnabled(bool enabled) { }
    }
}
