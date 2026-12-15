using System;
using System.Collections.Generic;
using AncientDungeon;
using AncientDungeon.Puzzle;
using LastDescent.Core;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Maya
{
    /// <summary>
    /// Online play of the Maya Temple puzzle map (PuzzleDungeon). One in-scene NetworkObject next to the puzzle:
    /// <list type="bullet">
    /// <item>The server runs the puzzle scripts as they are. Every piece of puzzle state (glyph dials, lever and dial locks,
    /// rune glows, braziers, push blocks, picture answers and time, collected orbs, orb pedestals, every
    /// <see cref="PuzzleSignal"/> and every door) is one int slot of a NetworkList that the server refreshes each frame.
    /// A client writes the slots back into its own copy of the scene, so both machines show the server's puzzle; a
    /// guest who joins late gets the whole list. The slots are collected in scene order, the same on every machine.</item>
    /// <item>Uses (E) of the owning player come in through <see cref="MayaPlayerNet"/>; <see cref="ServerUse"/> checks
    /// them (reach, <see cref="Interactable.onlyPlayer"/>, <see cref="Interactable.CanInteract"/>) and applies them.</item>
    /// <item>Messages (<see cref="PuzzleGame.Toast"/>) of the server's puzzle are shown on the client too.</item>
    /// <item>The host is P1 (west start), the guest P2 (east start): the guest claims P2 once the scene is ready there.</item>
    /// <item>Victory when both players stand in the exit room (the Win <see cref="ZoneMessage"/>): synced flag, then
    /// <see cref="GameEvents.RaiseRunEnded"/> on every machine, like the main run.</item>
    /// </list>
    /// Each machine's camera follows its own player full screen and never draws the partner's private hint layer.
    /// Opened in the editor without a session it does nothing, and the map stays a local two-player game.
    /// </summary>
    public class MayaTempleNet : NetworkBehaviour
    {
        private const string ViewP1 = "ViewP1", ViewP2 = "ViewP2";
        // Server: a use may come from this far (world units) past the interact radius (the guest's position lags a bit).
        private const float UseSlack = 1.5f;

        private static MayaTempleNet s_instance;
        private static bool s_localToast;

        private NetworkList<int> _state;
        private readonly NetworkVariable<bool> _won = new();
        private readonly List<Func<int>> _read = new();
        private readonly List<Action<int>> _write = new();
        private Interactable[] _uses = Array.Empty<Interactable>();
        private readonly List<ZoneMessage> _exits = new();
        private bool _networked;

        /// <summary>The live instance while the Maya Temple is loaded, or null.</summary>
        public static MayaTempleNet Instance => s_instance;

        private void Awake()
        {
            _state = new NetworkList<int>();
            SceneSingletonHelper.Register(ref s_instance, this);
            var nm = Unity.Netcode.NetworkManager.Singleton;
            _networked = nm && nm.IsListening;
            if (!_networked) return;
            // Set before the puzzle's own Start: the host is P1 and decides, the guest is P2 and mirrors.
            PuzzleGame.IsAuthority = nm.IsServer;
            PuzzleGame.LocalPlayer = nm.IsServer ? 0 : 1;
            SetupCamera(PuzzleGame.LocalPlayer);
        }

        /// <inheritdoc/>
        public override void OnDestroy()
        {
            SceneSingletonHelper.Unregister(ref s_instance, this);
            if (_networked)
            {
                PuzzleGame.IsAuthority = true;
                PuzzleGame.LocalPlayer = -1;
            }
            base.OnDestroy();
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            BuildSlots();
            _won.OnValueChanged += OnWonChanged;
            if (IsServer)
            {
                foreach (var read in _read) _state.Add(read());
                PuzzleGame.Toasted += ForwardToast;
            }
            else
            {
                if (_state.Count != _read.Count)
                    Debug.LogError($"[Maya] The server has {_state.Count} puzzle state slots and this machine {_read.Count}: " +
                                   "different builds of the PuzzleDungeon scene? The puzzle will not be mirrored.", this);
                ClaimPlayer2Rpc();
            }
            if (_won.Value) OnWonChanged(false, true); // joined after the win
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            _won.OnValueChanged -= OnWonChanged;
            PuzzleGame.Toasted -= ForwardToast;
        }

        private void LateUpdate()
        {
            if (!IsSpawned || _state.Count != _read.Count) return;
            if (IsServer)
            {
                for (int i = 0; i < _read.Count; i++)
                {
                    int v = _read[i]();
                    if (_state[i] != v) _state[i] = v;
                }
                CheckVictory();
            }
            else
            {
                // Every frame, so anything the client's own scripts changed meanwhile is put back to the server's state.
                for (int i = 0; i < _read.Count; i++)
                    if (_read[i]() != _state[i]) _write[i](_state[i]);
            }
        }

        // ---------------- State slots ----------------

        // Order matters only within a frame: dials before signals, so the glyph lock's lamps see the last turn before it locks.
        private void BuildSlots()
        {
            _read.Clear();
            _write.Clear();
            foreach (var d in Collect<GlyphDial>())
            {
                Slot(() => d.index, d.ApplyServerIndex);
                Slot(() => d.locked ? 1 : 0, v => d.locked = v != 0);
            }
            foreach (var l in Collect<Lever>()) Slot(() => l.locked ? 1 : 0, v => l.locked = v != 0);
            foreach (var r in Collect<RuneTile>()) Slot(() => r.IsLit ? 1 : 0, v => r.Glow(v != 0));
            foreach (var b in Collect<Brazier>()) Slot(() => b.lit ? 1 : 0, v => b.SetLit(v != 0));
            foreach (var b in Collect<PushBlock>()) Slot(() => PackOffset(b.Offset), v => b.ShowOffset(UnpackOffset(v)));
            foreach (var p in Collect<ChangingPicture>())
            {
                Slot(() => EncodeAnswer(p.Answer), v => p.ShowAnswer(DecodeAnswer(v, p.slots.Length)));
                Slot(() => Mathf.CeilToInt(p.TimeLeft * 10f), v => p.TimeLeft = v / 10f);
            }
            foreach (var game in Collect<PuzzleGame>())
            {
                if (game.Orbs == null) continue;
                for (int i = 0; i < game.Orbs.Length; i++)
                {
                    int orb = i;
                    Slot(() => game.HasOrb(orb) ? 1 : 0, v => { if (v != 0) game.CollectOrb(orb); });
                }
            }
            foreach (var o in Collect<OrbPickup>()) Slot(() => o.State, o.ApplyServerState);
            foreach (var s in Collect<PuzzleSignal>()) Slot(() => s.IsActive ? 1 : 0, v => s.ApplyServerState(v != 0));
            foreach (var d in Collect<DoorController>()) Slot(() => d.IsClosed ? 1 : 0, v => d.SetClosed(v != 0));

            _uses = Collect<Interactable>().ToArray();
            _exits.Clear();
            foreach (var z in Collect<ZoneMessage>()) if (z.kind == ZoneMessage.Kind.Win) _exits.Add(z);
        }

        private void Slot(Func<int> read, Action<int> write)
        {
            _read.Add(read);
            _write.Add(write);
        }

        // Scene order (roots in hierarchy order, then depth first): identical on every machine that loaded the same scene.
        private List<T> Collect<T>() where T : Component
        {
            var list = new List<T>();
            foreach (var root in gameObject.scene.GetRootGameObjects()) list.AddRange(root.GetComponentsInChildren<T>(true));
            return list;
        }

        private static int PackOffset(Vector2Int o) => (o.x + 1000) + (o.y + 1000) * 2000;
        private static Vector2Int UnpackOffset(int v) => new(v % 2000 - 1000, v / 2000 - 1000);

        // Leading 1 so an empty answer never equals a real one; 3 bits per symbol (at most 6 glyphs).
        private static int EncodeAnswer(int[] answer)
        {
            int code = 1;
            foreach (int a in answer) code = code * 8 + a;
            return code;
        }

        private static int[] DecodeAnswer(int code, int length)
        {
            var answer = new int[length];
            for (int i = length - 1; i >= 0; i--) { answer[i] = code % 8; code /= 8; }
            return answer;
        }

        // ---------------- Uses ----------------

        /// <summary>Index of <paramref name="it"/> among the scene's interactables (the same on every machine), or -1.</summary>
        public int IndexOf(Interactable it) => Array.IndexOf(_uses, it);

        /// <summary>
        /// Server: <paramref name="player"/> used interactable <paramref name="index"/>. Applied only if that player may use
        /// it now and stands within <paramref name="radius"/> (plus some slack for the guest's lag).
        /// </summary>
        public void ServerUse(TopDownPlayer player, int index, float radius)
        {
            if (!IsServer || !player || player.Frozen || index < 0 || index >= _uses.Length) return;
            var it = _uses[index];
            if (!it || !it.CanInteract) return;
            if (it.onlyPlayer >= 0 && it.onlyPlayer != player.playerIndex) return;
            Vector2 me = (Vector2)player.transform.position + new Vector2(0f, 0.35f); // same point as PlayerInteractor
            if (Vector2.Distance(me, it.InteractPoint) > radius + UseSlack) return;
            it.Interact();
        }

        /// <summary>Use <paramref name="it"/> on this machine only, without sending its message to the partner (steles: a hint read is the reader's to tell).</summary>
        public static void UseLocally(Interactable it)
        {
            s_localToast = true;
            try { it.Interact(); }
            finally { s_localToast = false; }
        }

        private void ForwardToast(string text, float seconds)
        {
            if (IsServer && !s_localToast) ToastRpc(text, seconds);
        }

        [Rpc(SendTo.NotServer)]
        private void ToastRpc(string text, float seconds) => PuzzleGame.Toast(text, seconds);

        // ---------------- Players ----------------

        // The guest's scene and objects are ready: hand them P2 (the server checks it is free or their own older connection).
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ClaimPlayer2Rpc(RpcParams rpcParams = default)
        {
            var p2 = MayaPlayerNet.Of(1);
            if (p2) p2.ServerGiveTo(rpcParams.Receive.SenderClientId);
        }

        // One full-screen view that follows this machine's player and never draws the partner's private hint layer.
        private static void SetupCamera(int local)
        {
            var coop = FindAnyObjectByType<CoopCamera>();
            if (!coop) return;
            TopDownPlayer me = null;
            foreach (var p in FindObjectsByType<TopDownPlayer>(FindObjectsSortMode.None))
                if (p.playerIndex == local) me = p;
            if (coop.secondCamera) coop.secondCamera.enabled = false;
            coop.secondCamera = null;
            coop.player2 = null;
            coop.player1 = me ? me.transform : null;

            var cam = coop.GetComponent<Camera>();
            cam.rect = new Rect(0f, 0f, 1f, 1f);
            int own = LayerMask.NameToLayer(local == 0 ? ViewP1 : ViewP2);
            int partner = LayerMask.NameToLayer(local == 0 ? ViewP2 : ViewP1);
            if (own >= 0) cam.cullingMask |= 1 << own;
            if (partner >= 0) cam.cullingMask &= ~(1 << partner);
            else Debug.LogError($"[Maya] Layers '{ViewP1}'/'{ViewP2}' are missing: private hints would show to both players.");
            if (me)
            {
                Vector3 at = me.transform.position + (Vector3)coop.offset;
                cam.transform.position = new Vector3(at.x, at.y, cam.transform.position.z);
            }
        }

        // ---------------- Victory ----------------

        private void CheckVictory()
        {
            var p2 = MayaPlayerNet.Of(1);
            if (_won.Value || !p2 || !p2.IsGuestControlled || TopDownPlayer.All.Count < 2) return;
            foreach (var zone in _exits)
            {
                bool all = true;
                foreach (var p in TopDownPlayer.All) all &= zone.area.Contains(p.transform.position);
                if (!all) continue;
                _won.Value = true;
                return;
            }
        }

        private void OnWonChanged(bool previous, bool won)
        {
            if (!won) return;
            foreach (var p in TopDownPlayer.All) p.Frozen = true;
            if (PuzzleGame.Instance) PuzzleGame.Instance.enabled = false; // its IMGUI HUD would draw over the victory screens
            GameEvents.RaiseRunEnded(true);
        }
    }
}
