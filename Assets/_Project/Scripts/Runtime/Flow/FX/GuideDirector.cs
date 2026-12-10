using System;
using System.Collections.Generic;
using LastDescent.Core;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Flow
{
    /// <summary>Which objective the floor guide line points at. Synced by <see cref="RunDirector"/>.</summary>
    public enum GuideStep : byte
    {
        None = 0,
        /// <summary>After Shard I: pillar 2 → corridor-2 entrance gate (role split).</summary>
        ToSplitGate = 1,
        /// <summary>Round 2: Defender → corridor-2 Seal Core.</summary>
        DefendCorridor2 = 2,
        /// <summary>Room 3 cleared: Attacker → room 4.</summary>
        AttackerToRoom4 = 3,
        /// <summary>Round 3: Defender → corridor-3 Seal Core.</summary>
        DefendCorridor3 = 4,
        /// <summary>Reunion: both → trader room.</summary>
        ToTrader = 5,
        /// <summary>Trader: both → boss gate.</summary>
        ToBossGate = 6,
    }

    /// <summary>One guide line: for <see cref="Step"/> and <see cref="Role"/> (None = everyone), draw From → To.</summary>
    [Serializable]
    public class GuideRoute
    {
        /// <summary>Objective step.</summary>
        public GuideStep Step;
        /// <summary>Who sees it (None = both).</summary>
        public PlayerRole Role;
        /// <summary>Start (pillar / collection point).</summary>
        public Transform From;
        /// <summary>Next objective.</summary>
        public Transform To;
    }

    /// <summary>
    /// Local: shows the guide line that matches the current <see cref="GuideStep"/> and the local player's role,
    /// so during the split each player only sees their own route. The line starts at the local player (follows
    /// them) and ends at the route's target; it hides once the player is standing at the target.
    /// </summary>
    public class GuideDirector : MonoBehaviour
    {
        [SerializeField] private GuideLine _line;
        [SerializeField] private List<GuideRoute> _routes = new();

        [Tooltip("Hide the line when the local player is this close to the target.")]
        [SerializeField, Min(0f)] private float _arrivedDistance = 1.5f;

        private GuideStep _step;
        private GuideRoute _route;
        private void OnEnable()
        {
            GameEvents.RoleAssigned += OnRoleAssigned;
            GameEvents.LocalPlayerSpawned += OnLocalPlayer;
        }

        private void OnDisable()
        {
            GameEvents.RoleAssigned -= OnRoleAssigned;
            GameEvents.LocalPlayerSpawned -= OnLocalPlayer;
        }

        /// <summary>Called by the director on every machine when the step changes.</summary>
        public void SetStep(GuideStep step)
        {
            _step = step;
            Refresh();
        }

        private void OnRoleAssigned(GameObject _, PlayerRole __) => Refresh();
        private void OnLocalPlayer(GameObject _) => Refresh();

        private void Refresh()
        {
            if (!_line) return;
            _route = Find(_step, LocalRole());
            if (_route == null || !_route.To) _line.Hide();
        }

        private void LateUpdate()
        {
            if (!_line || _route == null || !_route.To) return;
            var player = LocalPlayer();
            Vector3 from = player != null ? player.gameObject.transform.position : _route.From ? _route.From.position : _route.To.position;
            Vector3 to = _route.To.position;
            if (Vector2.Distance(from, to) <= _arrivedDistance) { _line.Hide(); return; }
            if (_line.IsShown) _line.SetEnds(from, to);
            else _line.Show(from, to);
        }

        private GuideRoute Find(GuideStep step, PlayerRole role)
        {
            if (step == GuideStep.None) return null;
            GuideRoute any = null;
            foreach (var r in _routes)
            {
                if (r.Step != step) continue;
                if (r.Role == role && role != PlayerRole.None) return r;
                if (r.Role == PlayerRole.None) any = r;
            }
            return any;
        }

        private static PlayerRole LocalRole() => LocalPlayer()?.Role ?? PlayerRole.None;

        private static IPlayerAvatar LocalPlayer()
        {
            var nm = NetworkManager.Singleton;
            if (!nm) return null;
            foreach (var p in PlayerRegistry.All)
                if (!p.IsBot && p.OwnerClientId == nm.LocalClientId) return p;
            return null;
        }

        /// <summary>Builder use.</summary>
        public void EditorSet(GuideLine line, List<GuideRoute> routes) { _line = line; _routes = routes; }
    }
}
