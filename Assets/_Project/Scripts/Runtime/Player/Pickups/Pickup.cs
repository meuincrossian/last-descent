using LastDescent.Core;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>
    /// Base for things lying on the floor (gold, scrap, energy, heal, weapons). Networked (server-authoritative
    /// NetworkTransform), trigger collider on layer Pickup, Dynamic Rigidbody2D with gravity 0.
    /// The server pulls it toward the nearest eligible player when close (magnet) and collects it on
    /// <see cref="OnTriggerEnter2D"/> / <see cref="OnTriggerStay2D"/>.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public abstract class Pickup : NetworkBehaviour
    {
        [SerializeField, Min(0f)] private float _magnetRadius = 2.5f;
        [SerializeField, Min(0f)] private float _magnetSpeed = 9f;
        [Tooltip("Seconds after spawning before it can be collected (lets the drop 'pop' first).")]
        [SerializeField, Min(0f)] private float _collectDelay = 0.35f;
        [Tooltip("Despawn after this many seconds (0 = never).")]
        [SerializeField, Min(0f)] private float _lifetime;

        private Rigidbody2D _body;
        private float _spawnTime;
        private IPlayerAvatar _recipient;
        private bool _collected;

        /// <summary>Only this player may take it (null = anyone).</summary>
        public IPlayerAvatar Recipient => _recipient;
        /// <summary>Whether the magnet pulls it.</summary>
        protected virtual bool UsesMagnet => _magnetRadius > 0f;

        /// <summary>Cache components; call base.</summary>
        protected virtual void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _body.gravityScale = 0f;
            GetComponent<Collider2D>().isTrigger = true;
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            _spawnTime = Time.time;
            _collected = false;
        }

        /// <summary>Server: only <paramref name="player"/> may collect it (e.g. the killer gets the gold).</summary>
        public void ServerSetRecipient(IPlayerAvatar player) => _recipient = player;

        /// <summary>
        /// Server: recipient by NGO client id (e.g. <see cref="DamageInfo.SourceClientId"/>). Prefers the human
        /// owned by that client over the bot (both belong to client 0 on the host). <see cref="DamageInfo.NoOwner"/> = anyone.
        /// </summary>
        public void ServerSetRecipientClient(ulong clientId)
        {
            _recipient = null;
            if (clientId == DamageInfo.NoOwner) return;
            foreach (var p in PlayerRegistry.All)
            {
                if (p.OwnerClientId != clientId) continue;
                if (_recipient == null || !p.IsBot) _recipient = p;
            }
        }

        /// <summary>Server: give it a little toss when it drops.</summary>
        public void ServerToss(Vector2 impulse)
        {
            if (IsServer) _body.AddForce(impulse, ForceMode2D.Impulse);
        }

        private bool Ready => IsSpawned && IsServer && !_collected && Time.time >= _spawnTime + _collectDelay;

        private void FixedUpdate()
        {
            if (!IsSpawned || !IsServer) return;
            if (_lifetime > 0f && Time.time > _spawnTime + _lifetime) { NetworkObject.Despawn(); return; }
            _body.linearVelocity = Vector2.MoveTowards(_body.linearVelocity, MagnetVelocity(), 40f * Time.fixedDeltaTime);
        }

        private Vector2 MagnetVelocity()
        {
            if (!UsesMagnet || !Ready) return Vector2.zero;
            IPlayerAvatar best = null;
            float bestSq = _magnetRadius * _magnetRadius;
            foreach (var p in PlayerRegistry.All)
            {
                if (!CanBeCollectedBy(p)) continue;
                float sq = ((Vector2)p.gameObject.transform.position - _body.position).sqrMagnitude;
                if (sq <= bestSq) { bestSq = sq; best = p; }
            }
            if (best == null) return Vector2.zero;
            Vector2 to = (Vector2)best.gameObject.transform.position + Vector2.up * 0.3f - _body.position;
            return to.normalized * _magnetSpeed;
        }

        private void OnTriggerEnter2D(Collider2D other) => TryCollectFrom(other);
        private void OnTriggerStay2D(Collider2D other) => TryCollectFrom(other);

        private void TryCollectFrom(Collider2D other)
        {
            if (!Ready) return;
            var player = other.GetComponentInParent<IPlayerAvatar>();
            if (player == null || !CanBeCollectedBy(player) || !CollectOnTouch(player)) return;
            ServerCollect(player);
        }

        /// <summary>Server: give the pickup to <paramref name="player"/> and despawn. Returns true on success.</summary>
        protected bool ServerCollect(IPlayerAvatar player)
        {
            if (_collected || !TryApply(player)) return false;
            _collected = true;
            CollectedRpc(player.gameObject.GetComponent<NetworkObject>());
            NetworkObject.Despawn();
            return true;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void CollectedRpc(NetworkObjectReference by) => OnCollectedFeedback();

        /// <summary>Every machine: play pickup feedback (sound hook / FX). Default does nothing.</summary>
        protected virtual void OnCollectedFeedback() { }

        /// <summary>Server: may this player take it right now?</summary>
        protected virtual bool CanBeCollectedBy(IPlayerAvatar player) =>
            player != null && player.Health && player.Health.IsAlive && (_recipient == null || ReferenceEquals(_recipient, player));

        /// <summary>Server: should touching collect it (weapons may require E instead)?</summary>
        protected virtual bool CollectOnTouch(IPlayerAvatar player) => true;

        /// <summary>Server: apply the effect. Return false to leave it on the floor (e.g. HP already full).</summary>
        protected abstract bool TryApply(IPlayerAvatar player);
    }
}
