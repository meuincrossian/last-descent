using System;
using LastDescent.Core;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>
    /// E: uses the nearest <see cref="IInteractable"/> within a radius (OverlapCircle). The driver shows the prompt
    /// (<see cref="PromptChanged"/>) and sends a request; the server repeats the search around its copy of the
    /// player and calls <see cref="IInteractable.Interact"/>. Interactables don't need a NetworkObject.
    /// </summary>
    public class Interactor : PlayerAbility
    {
        [SerializeField, Min(0.3f)] private float _radius = 1.4f;
        [Tooltip("Extra radius the server allows (position lag of client-owned players).")]
        [SerializeField, Min(0f)] private float _serverSlack = 1f;
        [SerializeField, Min(0.02f)] private float _refreshInterval = 0.1f;

        private static readonly Collider2D[] Hits = new Collider2D[32];
        private float _nextRefresh;
        private IInteractable _current;

        /// <summary>Interactable the driver would use now (null = none).</summary>
        public IInteractable Current => _current;
        /// <summary>Driver machine: prompt text changed (null = nothing in range). For the HUD.</summary>
        public event Action<string> PromptChanged;

        /// <inheritdoc/>
        protected override void Bind(IPlayerIntent intent) => intent.InteractPressed += OnInteractPressed;
        /// <inheritdoc/>
        protected override void Unbind(IPlayerIntent intent) => intent.InteractPressed -= OnInteractPressed;

        private void Update()
        {
            if (!Avatar.IsDriver || Time.time < _nextRefresh) return;
            _nextRefresh = Time.time + _refreshInterval;
            var found = Avatar.CanAct ? FindNearest(transform.position, _radius, transform.position) : null;
            if (ReferenceEquals(found, _current)) return;
            _current = found;
            PromptChanged?.Invoke(found?.Prompt);
        }

        private void OnInteractPressed()
        {
            if (!Avatar.CanAct) return;
            var target = FindNearest(transform.position, _radius, transform.position);
            if (target is Component c) InteractRpc(c.transform.position);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void InteractRpc(Vector2 targetPosition)
        {
            if (!Avatar.CanAct) return;
            var target = FindNearest(transform.position, _radius + _serverSlack, targetPosition);
            target?.Interact(gameObject);
        }

        /// <summary>Nearest usable interactable to <paramref name="closestTo"/> within <paramref name="radius"/> of <paramref name="center"/>.</summary>
        private IInteractable FindNearest(Vector2 center, float radius, Vector2 closestTo)
        {
            int n = Physics2D.OverlapCircle(center, radius, ContactFilter2D.noFilter, Hits);
            IInteractable best = null;
            float bestSq = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var it = Hits[i].GetComponentInParent<IInteractable>();
                if (it == null || !(it is Component c) || c.gameObject == gameObject || !it.CanInteract(gameObject)) continue;
                float sq = ((Vector2)c.transform.position - closestTo).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = it; }
            }
            return best;
        }
    }
}
