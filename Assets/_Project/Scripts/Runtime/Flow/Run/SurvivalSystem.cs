using System;
using System.Collections.Generic;
using LastDescent.Core;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Flow
{
    /// <summary>
    /// Server-side lose/revive rules (<see cref="SurvivalRules"/>). Normal rooms: any player death fails the run.
    /// Boss room: the player is downed; the partner revives by standing next to them for
    /// <see cref="FlowTuning.ReviveSeconds"/> (the reviver is locked in place and can still be hit);
    /// the revived player loses part of their max HP. Everyone down = Defeat.
    /// </summary>
    public class SurvivalSystem : NetworkBehaviour
    {
        [SerializeField] private FlowTuning _tuning;

        private readonly Dictionary<IPlayerAvatar, Action<Health>> _deathHandlers = new();
        private readonly Dictionary<IPlayerAvatar, ReviveTimer> _downed = new();
        private readonly Dictionary<IPlayerAvatar, IPlayerAvatar> _reviverOf = new();
        private float _nextProgressSend;

        /// <summary>Server: the team failed. Arg: reason text.</summary>
        public event Action<string> ServerTeamFailed;
        /// <summary>Provides the current phase (set by the director).</summary>
        public Func<RoundPhase> PhaseProvider { get; set; }

        /// <summary>Number of downed players.</summary>
        public int DownedCount => _downed.Count;

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            if (!IsServer) return;
            foreach (var p in PlayerRegistry.All) Track(p);
            PlayerRegistry.Added += Track;
            PlayerRegistry.Removed += Untrack;
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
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
            _downed.Remove(p);
            _reviverOf.Remove(p);
        }

        private RoundPhase Phase => PhaseProvider?.Invoke() ?? RoundPhase.Lobby;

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
                    CancelReviveBy(p);
                    _downed[p] = new ReviveTimer(_tuning ? _tuning.ReviveSeconds : 5f);
                    p.ServerSetControlEnabled(false);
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
            float radius = _tuning ? _tuning.ReviveRadius : 1.5f;
            bool send = Time.time >= _nextProgressSend;
            if (send) _nextProgressSend = Time.time + 0.1f;

            foreach (var downed in new List<IPlayerAvatar>(_downed.Keys))
            {
                var timer = _downed[downed];
                var reviver = FindReviver(downed, radius);
                var state = timer.Tick(Time.deltaTime, reviver != null);

                if (state == ReviveState.Reviving && !_reviverOf.ContainsKey(downed))
                {
                    _reviverOf[downed] = reviver;
                    reviver.ServerSetControlEnabled(false); // "stand and tank: can only revive"
                }
                if (state == ReviveState.Cancelled)
                {
                    ReleaseReviver(downed);
                    ProgressRpc(Ref(downed), -1f);
                }
                else if (state == ReviveState.Reviving && send)
                {
                    ProgressRpc(Ref(downed), timer.Progress);
                }
                else if (state == ReviveState.Completed)
                {
                    Revive(downed);
                }
            }
        }

        private IPlayerAvatar FindReviver(IPlayerAvatar downed, float radius)
        {
            if (_reviverOf.TryGetValue(downed, out var current))
                return current?.Health && current.Health.IsAlive ? current : null;
            Vector2 at = downed.gameObject.transform.position;
            foreach (var p in PlayerRegistry.All)
            {
                if (p == downed || _downed.ContainsKey(p) || _reviverOf.ContainsValue(p)) continue;
                if (!p.Health || !p.Health.IsAlive) continue;
                if (Vector2.Distance(p.gameObject.transform.position, at) <= radius) return p;
            }
            return null;
        }

        private void Revive(IPlayerAvatar downed)
        {
            float fraction = _tuning ? _tuning.ReviveHealthFraction : 0.5f;
            float penalty = _tuning ? _tuning.ReviveMaxHealthPenalty : 0.2f;
            downed.Health.Revive(fraction, penalty);
            downed.ServerSetControlEnabled(true);
            ReleaseReviver(downed);
            _downed.Remove(downed);
            ProgressRpc(Ref(downed), 1f);
        }

        private void ReleaseReviver(IPlayerAvatar downed)
        {
            if (!_reviverOf.TryGetValue(downed, out var reviver)) return;
            _reviverOf.Remove(downed);
            if (reviver?.Health && reviver.Health.IsAlive) reviver.ServerSetControlEnabled(true);
        }

        private void CancelReviveBy(IPlayerAvatar reviver)
        {
            foreach (var kv in new List<KeyValuePair<IPlayerAvatar, IPlayerAvatar>>(_reviverOf))
                if (kv.Value == reviver) { _reviverOf.Remove(kv.Key); _downed[kv.Key].Reset(); ProgressRpc(Ref(kv.Key), -1f); }
        }

        /// <summary>Server: revive everyone still down at full health (boss beaten), no penalty.</summary>
        public void ServerReviveAllForFree()
        {
            if (!IsServer) return;
            foreach (var p in new List<IPlayerAvatar>(_downed.Keys))
            {
                p.Health.Revive(1f, 0f);
                p.ServerSetControlEnabled(true);
                ReleaseReviver(p);
            }
            _downed.Clear();
        }

        private static NetworkObjectReference Ref(IPlayerAvatar p) =>
            p.gameObject.TryGetComponent<NetworkObject>(out var no) ? new NetworkObjectReference(no) : default;

        [Rpc(SendTo.ClientsAndHost)]
        private void DownedRpc(NetworkObjectReference player)
        {
            if (player.TryGet(out var no)) GameEvents.RaisePlayerDowned(no.gameObject);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ProgressRpc(NetworkObjectReference player, float progress)
        {
            if (player.TryGet(out var no)) GameEvents.RaiseReviveProgress(no.gameObject, progress);
        }
    }
}
