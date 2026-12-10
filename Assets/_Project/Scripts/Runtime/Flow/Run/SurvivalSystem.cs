using System;
using System.Collections.Generic;
using LastDescent.Core;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Flow
{
    /// <summary>One revive update as seen on every machine (<see cref="SurvivalSystem.ClientReviveStatus"/>).</summary>
    public readonly struct ReviveStatus
    {
        /// <summary>The downed player.</summary>
        public readonly GameObject Downed;
        /// <summary>The partner currently reviving, or null when the revive stopped.</summary>
        public readonly GameObject Reviver;
        /// <summary>-1 = stopped/cancelled, 0..1 = running, 1 = revived.</summary>
        public readonly float Progress;
        /// <summary>Seconds still needed (0 when not running).</summary>
        public readonly float SecondsLeft;

        /// <summary>Create a status.</summary>
        public ReviveStatus(GameObject downed, GameObject reviver, float progress, float secondsLeft)
        {
            Downed = downed; Reviver = reviver; Progress = progress; SecondsLeft = secondsLeft;
        }

        /// <summary>True while a revive is running.</summary>
        public bool IsRunning => Reviver && Progress >= 0f && Progress < 1f;
    }

    /// <summary>
    /// Server-side lose/revive rules (<see cref="SurvivalRules"/>). Normal rooms: any player death fails the run.
    /// Boss room: the player is downed; a living partner revives them automatically by staying within
    /// <see cref="FlowTuning.ReviveRadius"/> for <see cref="FlowTuning.ReviveSeconds"/>. The reviver is NOT locked:
    /// they can walk and fight while reviving; stepping out of the radius resets progress to 0. The reviver may
    /// cancel (<see cref="RequestCancelRevive"/>, Q / CANCEL button): progress resets and the revive does not restart
    /// until they step out of the radius and back in. Progress is broadcast to every machine
    /// (<see cref="ClientReviveStatus"/>, <see cref="GameEvents.ReviveProgress"/>) about 10 times a second.
    /// The revived player loses part of their max HP. Everyone down = Defeat.
    /// </summary>
    public class SurvivalSystem : NetworkBehaviour
    {
        [SerializeField] private FlowTuning _tuning;

        private static SurvivalSystem _spawned;

        private readonly Dictionary<IPlayerAvatar, Action<Health>> _deathHandlers = new();
        private readonly Dictionary<IPlayerAvatar, ReviveTimer> _downed = new();
        private readonly Dictionary<IPlayerAvatar, IPlayerAvatar> _reviverOf = new();
        private float _nextProgressSend;

        /// <summary>Server: the team failed. Arg: reason text.</summary>
        public event Action<string> ServerTeamFailed;
        /// <summary>Provides the current phase (set by the director).</summary>
        public Func<RoundPhase> PhaseProvider { get; set; }

        /// <summary>
        /// Every machine: a revive started, progressed, finished or stopped (see <see cref="ReviveStatus"/>).
        /// Raised from an RPC, so it also fires on the host. Used by the revive countdown UI.
        /// </summary>
        public static event Action<ReviveStatus> ClientReviveStatus;

        /// <summary>Number of downed players.</summary>
        public int DownedCount => _downed.Count;

        /// <summary>
        /// Any machine: the local (human) player gives up the revive they are running. The server resets that
        /// revive and blocks it until the reviver steps out of the radius. No effect if they are not reviving.
        /// </summary>
        public static void RequestCancelRevive()
        {
            if (_spawned && _spawned.IsSpawned) _spawned.CancelReviveRpc();
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            _spawned = this;
            if (!IsServer) return;
            foreach (var p in PlayerRegistry.All) Track(p);
            PlayerRegistry.Added += Track;
            PlayerRegistry.Removed += Untrack;
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            if (_spawned == this) _spawned = null;
            if (!IsServer) return;
            PlayerRegistry.Added -= Track;
            PlayerRegistry.Removed -= Untrack;
            foreach (var p in new List<IPlayerAvatar>(_deathHandlers.Keys)) Untrack(p);
        }

        private void Track(IPlayerAvatar p)
        {
            if (p?.Health == null || _deathHandlers.ContainsKey(p)) return;
            Action<Health> handler = _ => OnPlayerDied(p);
            _deathHandlers[p] = handler;
            p.Health.Died += handler;
        }

        private void Untrack(IPlayerAvatar p)
        {
            if (p == null) return;
            if (_deathHandlers.TryGetValue(p, out var h) && p.Health) p.Health.Died -= h;
            _deathHandlers.Remove(p);
            if (_reviverOf.Remove(p)) SendStopped(p);
            _downed.Remove(p);
            StopRevivesBy(p);
        }

        private RoundPhase Phase => PhaseProvider?.Invoke() ?? RoundPhase.Lobby;
        private float Radius => _tuning ? _tuning.ReviveRadius : 2f;

        private void OnPlayerDied(IPlayerAvatar p)
        {
            if (!IsServer) return;
            switch (SurvivalRules.OnPlayerDied(Phase))
            {
                case DeathOutcome.Defeat:
                    Debug.Log($"[Flow] Defeat trigger: {p.gameObject.name} (role {p.Role}) died in phase {Phase} (one down = both lose).", this);
                    ServerTeamFailed?.Invoke("A raider has fallen.");
                    break;
                case DeathOutcome.Downed:
                    StopRevivesBy(p);
                    _downed[p] = new ReviveTimer(_tuning ? _tuning.ReviveSeconds : 5f);
                    p.ServerSetControlEnabled(false); // the DOWNED player is locked; the reviver never is
                    DownedRpc(Ref(p));
                    if (SurvivalRules.IsTeamWiped(PlayerRegistry.All.Count, _downed.Count))
                    {
                        Debug.Log($"[Flow] Defeat trigger: team wiped in phase {Phase} ({_downed.Count}/{PlayerRegistry.All.Count} downed).", this);
                        ServerTeamFailed?.Invoke("Both raiders are down.");
                    }
                    break;
            }
        }

        private void Update()
        {
            if (!IsServer || _downed.Count == 0) return;
            if (!PhaseTable.AllowsRevive(Phase)) return;
            float radius = Radius;
            bool send = Time.time >= _nextProgressSend;
            if (send) _nextProgressSend = Time.time + 0.1f;

            foreach (var downed in new List<IPlayerAvatar>(_downed.Keys))
            {
                var timer = _downed[downed];
                var reviver = FindReviver(downed, radius);
                _reviverOf.TryGetValue(downed, out var previous);
                var state = timer.Tick(Time.deltaTime, reviver != null);

                switch (state)
                {
                    case ReviveState.Reviving:
                        _reviverOf[downed] = reviver;
                        if (send || previous != reviver) SendStatus(downed, reviver, timer.Progress, timer.SecondsLeft);
                        break;
                    case ReviveState.Completed:
                        Revive(downed);
                        break;
                    default: // Idle (nobody in range, or blocked after a cancel) / Cancelled (left the radius)
                        if (_reviverOf.Remove(downed) || state == ReviveState.Cancelled) SendStopped(downed);
                        break;
                }
            }
        }

        /// <summary>A living, non-downed partner within <paramref name="radius"/>; the current reviver wins ties.</summary>
        private IPlayerAvatar FindReviver(IPlayerAvatar downed, float radius)
        {
            Vector2 at = downed.gameObject.transform.position;
            if (_reviverOf.TryGetValue(downed, out var current) && CanRevive(current, downed, at, radius)) return current;
            IPlayerAvatar best = null; float bestD = float.MaxValue;
            foreach (var p in PlayerRegistry.All)
            {
                if (!CanRevive(p, downed, at, radius)) continue;
                float d = Vector2.Distance(p.gameObject.transform.position, at);
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }

        private bool CanRevive(IPlayerAvatar p, IPlayerAvatar downed, Vector2 at, float radius)
        {
            if (p == null || p == downed || _downed.ContainsKey(p) || !p.gameObject) return false;
            if (!p.Health || !p.Health.IsAlive) return false;
            foreach (var kv in _reviverOf) if (kv.Value == p && kv.Key != downed) return false; // busy with someone else
            return Vector2.Distance(p.gameObject.transform.position, at) <= radius;
        }

        private void Revive(IPlayerAvatar downed)
        {
            float fraction = _tuning ? _tuning.ReviveHealthFraction : 0.5f;
            float penalty = _tuning ? _tuning.ReviveMaxHealthPenalty : 0.2f;
            downed.Health.Revive(fraction, penalty);
            downed.ServerSetControlEnabled(true);
            _reviverOf.Remove(downed);
            _downed.Remove(downed);
            SendStatus(downed, null, 1f, 0f);
        }

        /// <summary>Server: <paramref name="reviver"/> went down/left; stop whatever revive they were running.</summary>
        private void StopRevivesBy(IPlayerAvatar reviver)
        {
            foreach (var kv in new List<KeyValuePair<IPlayerAvatar, IPlayerAvatar>>(_reviverOf))
            {
                if (kv.Value != reviver) continue;
                _reviverOf.Remove(kv.Key);
                if (_downed.TryGetValue(kv.Key, out var timer)) timer.Reset();
                SendStopped(kv.Key);
            }
        }

        /// <summary>Server: the human player of <paramref name="clientId"/> gives up their running revive.</summary>
        private void ServerCancelRevive(ulong clientId)
        {
            foreach (var kv in new List<KeyValuePair<IPlayerAvatar, IPlayerAvatar>>(_reviverOf))
            {
                var reviver = kv.Value;
                if (reviver == null || reviver.IsBot || reviver.OwnerClientId != clientId) continue;
                _reviverOf.Remove(kv.Key);
                if (_downed.TryGetValue(kv.Key, out var timer)) timer.Cancel();
                SendStopped(kv.Key);
                Debug.Log($"[Flow] Revive of {kv.Key.gameObject.name} cancelled by {reviver.gameObject.name}; step out of range to retry.", this);
            }
        }

        /// <summary>Server: revive everyone still down at full health (boss beaten), no penalty.</summary>
        public void ServerReviveAllForFree()
        {
            if (!IsServer) return;
            foreach (var p in new List<IPlayerAvatar>(_downed.Keys))
            {
                p.Health.Revive(1f, 0f);
                p.ServerSetControlEnabled(true);
                if (_reviverOf.Remove(p)) SendStatus(p, null, 1f, 0f);
            }
            _downed.Clear();
        }

        private void SendStopped(IPlayerAvatar downed) => SendStatus(downed, null, -1f, 0f);

        private void SendStatus(IPlayerAvatar downed, IPlayerAvatar reviver, float progress, float secondsLeft)
        {
            if (downed == null || !downed.gameObject) return;
            ReviveStatusRpc(Ref(downed), reviver != null && reviver.gameObject ? Ref(reviver) : default, progress, secondsLeft);
        }

        private static NetworkObjectReference Ref(IPlayerAvatar p) =>
            p.gameObject.TryGetComponent<NetworkObject>(out var no) ? new NetworkObjectReference(no) : default;

        [Rpc(SendTo.ClientsAndHost)]
        private void DownedRpc(NetworkObjectReference player)
        {
            if (player.TryGet(out var no)) GameEvents.RaisePlayerDowned(no.gameObject);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ReviveStatusRpc(NetworkObjectReference downed, NetworkObjectReference reviver, float progress, float secondsLeft)
        {
            if (!downed.TryGet(out var no)) return;
            GameObject reviverObject = reviver.TryGet(out var r) ? r.gameObject : null;
            GameEvents.RaiseReviveProgress(no.gameObject, progress);
            ClientReviveStatus?.Invoke(new ReviveStatus(no.gameObject, reviverObject, progress, secondsLeft));
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void CancelReviveRpc(RpcParams rpcParams = default) => ServerCancelRevive(rpcParams.Receive.SenderClientId);
    }
}
