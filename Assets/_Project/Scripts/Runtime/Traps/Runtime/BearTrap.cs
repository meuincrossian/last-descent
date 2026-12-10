using LastDescent.Core;
using LastDescent.FX;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Traps
{
    /// <summary>
    /// Kẹp gấu — single use. Snaps shut on the first enemy that steps on it, deals heavy damage, drags it
    /// onto the jaws and roots it. When the victim dies the spent trap frees its cell, fades and despawns.
    /// Stats: Damage on snap, Duration = root seconds (0 = until the victim dies).
    /// </summary>
    public class BearTrap : ContactTrap
    {
        private enum State : byte { Armed = 0, Holding = 1, Spent = 2 }

        [SerializeField] private SpriteRenderer _sprite;
        [Tooltip("Frames from fully open to fully shut.")]
        [SerializeField] private Sprite[] _snapFrames;
        [SerializeField, Min(0.01f)] private float _snapTime = 0.1f;
        [Tooltip("Units per second the victim is dragged onto the jaws.")]
        [SerializeField, Min(0f)] private float _pullSpeed = 6f;
        [SerializeField, Min(0f)] private float _spentLinger = 1.2f;
        [SerializeField, Min(0.01f)] private float _fadeTime = 0.6f;

        private readonly NetworkVariable<State> _state = new(State.Armed);
        private readonly NetworkVariable<double> _snappedAt = new();

        private Health _victim;
        private Rigidbody2D _victimBody;
        private float _despawnAt = -1f;
        private Vector3 _spriteBase;

        /// <summary>True until it has caught something.</summary>
        public bool Armed => _state.Value == State.Armed;

        protected override void Awake()
        {
            base.Awake();
            if (_sprite) _spriteBase = _sprite.transform.localPosition;
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            _state.OnValueChanged += OnStateChanged;
            if (_state.Value == State.Spent) ReleaseCells();
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            _state.OnValueChanged -= OnStateChanged;
            if (_victim) _victim.Died -= OnVictimDied;
            base.OnNetworkDespawn();
        }

        /// <inheritdoc/>
        protected override void OnEnemyEntered(Health enemy)
        {
            if (_state.Value != State.Armed) return;
            var s = Stats;
            _victim = enemy;
            _victimBody = enemy.GetComponent<Rigidbody2D>();
            _victim.Died += OnVictimDied;
            var status = enemy.GetComponent<StatusEffects>();
            if (status) status.Root(s.Duration > 0f ? s.Duration : float.PositiveInfinity);
            _snappedAt.Value = NetworkManager.ServerTime.Time;
            _state.Value = State.Holding;
            TryHit(enemy, s.Damage, 0f);
        }

        /// <inheritdoc/>
        protected override void ServerTick(float dt)
        {
            if (_state.Value == State.Holding)
            {
                if (!_victim || !_victim.IsAlive) { BecomeSpent(); return; }
                Vector2 target = transform.position;
                if (_victimBody)
                {
                    _victimBody.linearVelocity = Vector2.zero;
                    _victimBody.MovePosition(Vector2.MoveTowards(_victimBody.position, target, _pullSpeed * dt));
                }
                else
                {
                    _victim.transform.position = Vector2.MoveTowards(_victim.transform.position, target, _pullSpeed * dt);
                }
            }
            else if (_state.Value == State.Spent && _despawnAt > 0f && Time.time >= _despawnAt)
            {
                _despawnAt = -1f;
                NetworkObject.Despawn(true);
            }
        }

        private void OnVictimDied(Health h) { if (IsServer) BecomeSpent(); }

        private void BecomeSpent()
        {
            if (_state.Value == State.Spent) return;
            if (_victim) _victim.Died -= OnVictimDied;
            _victim = null;
            _victimBody = null;
            _state.Value = State.Spent;
            _despawnAt = Time.time + _spentLinger + _fadeTime;
        }

        private void OnStateChanged(State previous, State value)
        {
            if (value == State.Holding) FXEvents.PixelFx(PixelFxId.RootSnare, transform.position);
            if (value != State.Spent) return;
            ReleaseCells();
            FadeOut(_fadeTime, _spentLinger);
        }

        private void Update()
        {
            if (!_sprite || _snapFrames == null || _snapFrames.Length == 0) return;
            if (!IsSpawned || _state.Value == State.Armed) { _sprite.sprite = _snapFrames[0]; return; }

            float shut = Mathf.Clamp01((NetTime - (float)_snappedAt.Value) / _snapTime);
            int last = _snapFrames.Length - 1;
            _sprite.sprite = _snapFrames[Mathf.Clamp(Mathf.RoundToInt(shut * last), 0, last)];
            // jaws rattle while the victim struggles
            _sprite.transform.localPosition = _state.Value == State.Holding
                ? _spriteBase + (Vector3)(Random.insideUnitCircle * 0.03f)
                : _spriteBase;
        }
    }
}
