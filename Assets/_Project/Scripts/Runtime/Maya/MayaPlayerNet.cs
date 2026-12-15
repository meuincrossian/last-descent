using AncientDungeon;
using AncientDungeon.Puzzle;
using LastDescent.Core;
using LastDescent.Net;
using LastDescent.Player;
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

        // Map 1's lobby "villager" look before the roles: Hunter_A for P1 (the host), Hunter_B for P2 (the guest),
        // the same skins the two players wear in map 1 (PlayerAvatar.LobbySkin). 3 x 4 sheet: idle + walk, 4 facings.
        [Tooltip("Map 1 lobby skin sheet (LastDescentLobby/Sprites/Hunter_A or Hunter_B).")]
        [SerializeField] private Texture2D _skin;
        private const float SkinPixelsPerUnit = 72f;            // as Player.prefab's PlayerVisuals
        private static readonly Vector2 SkinPivot = new(0.5f, 1f / 6f);
        private const float WalkFps = 8f;
        // The hunter is ~46 px of a 72 px frame (0.64 units); 1 tile = 1 unit. Scaled so the villager stands about
        // 2 tiles tall. Only the picture is scaled: the collider (and so where the player fits) is unchanged.
        private const float SkinScale = 3.1f;
        private const float InteractReach = 1.4f;              // map 1's Interactor reach
        private HunterSkinSheet _sheet;
        private Facing _facing = Facing.Front;
        private float _walkClock;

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
            _interactor.radius = InteractReach; // also the server's check for the guest's uses (ServerUse)
            SetupSkin();
            var nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm && nm.IsListening) SetDriven(false); // nobody drives it until the network says who
            else if (_player.playerIndex != 0)
            {
                // No session (scene opened in the editor): only P1 plays here, WASD + E/F. No shared keyboard.
                _player.controls = TopDownPlayer.Controls.Arrows; // = not driven from this keyboard
                _interactor.enabled = false;
            }
            else ApplyKeys();
        }

        private void SetupSkin()
        {
            if (!_skin || !_player.body) return;
            _sheet = new HunterSkinSheet(_skin, SkinPixelsPerUnit, SkinPivot);
            // The sheet's pivot is at the feet, which is where this object stands (the old sprite was centred above).
            _player.body.transform.localPosition = Vector3.zero;
            _player.body.transform.localScale = new Vector3(SkinScale, SkinScale, 1f);
            _player.body.sprite = _sheet.Get(_facing, -1);
        }

        // Idle / walk frame for the current move input (this machine's keys, or the mirrored input of the partner).
        private void AnimateSkin()
        {
            if (_sheet == null || !_player.body) return;
            Vector2 move = _player.MoveInput;
            bool walking = move.sqrMagnitude > 0.01f;
            if (walking)
                _facing = Mathf.Abs(move.x) > Mathf.Abs(move.y)
                    ? (move.x < 0f ? Facing.Left : Facing.Right)
                    : (move.y > 0f ? Facing.Back : Facing.Front);
            _walkClock = walking ? _walkClock + Time.deltaTime * WalkFps : 0f;
            _player.body.flipX = false; // the sheet has real left/right rows (TopDownPlayer flips for the old sprite)
            _player.body.sprite = _sheet.Get(_facing, walking ? Mathf.FloorToInt(_walkClock) : -1);
        }

        // E or F to use (map 1 uses E; F has nothing else to do in this map). WASD moves (TopDownPlayer).
        private void ApplyKeys()
        {
            _player.controls = TopDownPlayer.Controls.WASD;
            _interactor.key = Key.E;
            _interactor.altKey = Key.F;
            _interactor.keyLabel = "E";
            _interactor.radius = InteractReach;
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
            AnimateSkin();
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
                ApplyKeys();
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
