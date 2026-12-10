using System;
using System.Collections.Generic;
using LastDescent.Core;
using LastDescent.FX;
using LastDescent.Player;
using PrimeTween;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Traps
{
    /// <summary>
    /// Base of every buildable trap. Gameplay (targeting, damage, economy) runs on the server only;
    /// every machine animates from the synced level/state and the network server time.
    /// Traps only ever hurt <see cref="Team.Enemy"/>.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public abstract class Trap : NetworkBehaviour, IInteractable
    {
        [SerializeField] private TrapDefinition _definition;
        [Tooltip("Child scaled per level. Tint applies to every SpriteRenderer under the trap.")]
        [SerializeField] private Transform _visual;
        [Tooltip("Impulse applied to enemies on hit.")]
        [SerializeField, Min(0f)] private float _knockback;

        private readonly NetworkVariable<byte> _level = new(1);
        private readonly NetworkVariable<ulong> _builderClientId = new(DamageInfo.NoOwner);
        private readonly NetworkVariable<int> _invested = new();
        private readonly NetworkVariable<double> _builtAt = new();

        private readonly Dictionary<Health, float> _nextHitTime = new();
        private readonly List<Vector2Int> _cells = new();
        private SpriteRenderer[] _renderers;
        private Color[] _baseColors;
        private Vector3 _visualBaseScale = Vector3.one;

        /// <summary>Raised on every machine when a trap spawns.</summary>
        public static event Action<Trap> AnySpawned;
        /// <summary>Raised on every machine when a trap despawns (sold, spent or scene end).</summary>
        public static event Action<Trap> AnyDespawned;
        /// <summary>Raised on every machine when this trap's level changes. Args: trap, new level.</summary>
        public event Action<Trap, int> LevelChanged;

        /// <summary>Data asset.</summary>
        public TrapDefinition Definition => _definition;
        /// <summary>Current level (1-based).</summary>
        public int Level => IsSpawned ? _level.Value : 1;
        /// <summary>Stats at the current level.</summary>
        public TrapLevelStats Stats => _definition ? _definition.Stats(Level) : default;
        /// <summary>True when another upgrade is possible.</summary>
        public bool CanUpgrade => _definition && Level < _definition.MaxLevel;
        /// <summary>Scrap paid so far (build + upgrades).</summary>
        public int Invested => _invested.Value;
        /// <summary>Client id of the player who built it.</summary>
        public ulong BuilderClientId => _builderClientId.Value;
        /// <summary>Cell under the trap's origin.</summary>
        public Vector2Int AnchorCell => GridMath.WorldToCell(transform.position);
        /// <summary>Cells this trap covers.</summary>
        public IReadOnlyList<Vector2Int> Cells => _cells;

        /// <summary>Network server time (same on every machine, local time before spawn).</summary>
        protected float NetTime => IsSpawned && NetworkManager ? (float)NetworkManager.ServerTime.Time : Time.time;
        /// <summary>Seconds since the trap was built, on the shared clock.</summary>
        protected float Age => IsSpawned ? (float)(NetworkManager.ServerTime.Time - _builtAt.Value) : Time.time;
        /// <summary>Visual root (may be the trap itself).</summary>
        protected Transform Visual => _visual ? _visual : transform;

        protected virtual void Awake()
        {
            _renderers = GetComponentsInChildren<SpriteRenderer>(true);
            _baseColors = new Color[_renderers.Length];
            for (int i = 0; i < _renderers.Length; i++) _baseColors[i] = _renderers[i].color;
            _visualBaseScale = Visual.localScale;
        }

        /// <inheritdoc/>
        public override void OnNetworkSpawn()
        {
            if (IsServer) _builtAt.Value = NetworkManager.ServerTime.Time;
            GridMath.Cells(AnchorCell, _definition ? _definition.Footprint : null, _cells);
            TrapRegistry.Register(this, _cells);
            _level.OnValueChanged += OnLevelValueChanged;
            ApplyLevelVisual(Level, false);
            if (Age < 1f) FXEvents.PixelFx(PixelFxId.Poof, transform.position); // just built (not a late-join sync)
            AnySpawned?.Invoke(this);
        }

        /// <inheritdoc/>
        public override void OnNetworkDespawn()
        {
            _level.OnValueChanged -= OnLevelValueChanged;
            TrapRegistry.Unregister(this);
            Tween.StopAll(Visual);
            AnyDespawned?.Invoke(this);
        }

        /// <summary>Server: record who built it and what it cost. Call right after spawning.</summary>
        public void ServerInit(ulong builderClientId, int scrapPaid)
        {
            if (!IsServer) return;
            _builderClientId.Value = builderClientId;
            _invested.Value = scrapPaid;
        }

        /// <summary>Scrap the next upgrade costs (0 at max level).</summary>
        public int NextUpgradeCost(ScrapRules rules) =>
            CanUpgrade && rules ? rules.UpgradeCost(_definition.ScrapCost, Level) : 0;

        /// <summary>Scrap returned if sold now.</summary>
        public int SellValue => _definition ? ScrapMath.Refund(Invested, _definition.SellRefund) : 0;

        /// <summary>Server: pay from <paramref name="payer"/> and raise the level by one.</summary>
        public BuildResult ServerUpgrade(Wallet payer, ScrapRules rules)
        {
            if (!IsServer || !payer) return BuildResult.NoTrapHere;
            int cost = NextUpgradeCost(rules);
            // The Defender builds with gold (HUD design), so upgrades are paid in gold too.
            var result = PlacementRules.ValidateUpgrade(PlayerRole.Defender, true, Level,
                _definition ? _definition.MaxLevel : 1, payer.Get(Currency.Gold), cost);
            if (result != BuildResult.Ok) return result;
            if (!payer.TrySpend(Currency.Gold, cost)) return BuildResult.NotEnoughScrap;
            _invested.Value += cost;
            _level.Value = (byte)(Level + 1);
            OnServerLevelChanged();
            return BuildResult.Ok;
        }

        // ---------- E: upgrade (GDD: "E nâng cấp bẫy đang trỏ") ----------

        // Upgrade rules live on the Defender's TrapPlacer loadout; every machine can reach them through the registry.
        private static ScrapRules DefenderRules()
        {
            var defender = PlayerRegistry.WithRole(PlayerRole.Defender);
            var placer = defender != null ? defender.gameObject.GetComponent<TrapPlacer>() : null;
            return placer && placer.Loadout ? placer.Loadout.Rules : null;
        }

        /// <inheritdoc/>
        public string Prompt
        {
            get
            {
                if (!CanUpgrade) return $"{(_definition ? _definition.DisplayName : "Trap")} (max level)";
                var rules = DefenderRules();
                return $"Upgrade {_definition.DisplayName} to Lv {Level + 1} ({NextUpgradeCost(rules)} gold, {(rules ? rules.UpgradeEnergyCost : 0)} mana)";
            }
        }

        /// <inheritdoc/>
        public bool CanInteract(GameObject interactor)
        {
            var avatar = interactor ? interactor.GetComponentInParent<IPlayerAvatar>() : null;
            return IsSpawned && CanUpgrade && avatar != null && avatar.Role == PlayerRole.Defender && avatar.Wallet;
        }

        /// <inheritdoc/>
        public void Interact(GameObject interactor)
        {
            if (!IsServer || !CanInteract(interactor)) return;
            var avatar = interactor.GetComponentInParent<IPlayerAvatar>();
            var rules = DefenderRules();
            int mana = rules ? rules.UpgradeEnergyCost : 0;
            var weapons = avatar.gameObject.GetComponent<WeaponHolder>();
            var result = weapons && weapons.Energy < mana ? BuildResult.NotEnoughEnergy : ServerUpgrade(avatar.Wallet, rules);
            if (result == BuildResult.Ok && weapons) weapons.ServerSpendEnergy(mana);
            string text = result switch
            {
                BuildResult.Ok => $"{_definition.DisplayName} upgraded to Lv {Level}.",
                BuildResult.NotEnoughScrap => $"Need {NextUpgradeCost(rules)} gold to upgrade.",
                BuildResult.NotEnoughEnergy => $"Need {mana} mana to upgrade.",
                _ => "Can't upgrade this trap.",
            };
            UpgradeResultRpc(text, RpcTarget.Single(avatar.OwnerClientId, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void UpgradeResultRpc(string text, RpcParams rpcParams = default) => GameEvents.RaiseNotify(text, 2f);

        /// <summary>Server: refund part of the invested scrap to <paramref name="payee"/> and remove the trap. Returns the refund.</summary>
        public int ServerSell(Wallet payee)
        {
            if (!IsServer || !IsSpawned) return 0;
            int refund = SellValue;
            if (payee && refund > 0) payee.Add(Currency.Scrap, refund);
            NetworkObject.Despawn(true);
            return refund;
        }

        /// <summary>Server hook after an upgrade (refresh cached stats).</summary>
        protected virtual void OnServerLevelChanged() { }

        /// <summary>Living enemy <see cref="Health"/> that owns <paramref name="c"/>, or null. Players are never returned.</summary>
        protected static Health EnemyFrom(Collider2D c)
        {
            if (!c) return null;
            var h = c.GetComponentInParent<Health>();
            return h && h.IsAlive && h.Team == Team.Enemy ? h : null;
        }

        /// <summary>Server: damage <paramref name="target"/> if its per-target cooldown elapsed. Returns true on a hit.</summary>
        protected bool TryHit(Health target, float damage, float cooldown)
        {
            if (!IsServer || !target || !target.IsAlive || target.Team != Team.Enemy || damage <= 0f) return false;
            if (_nextHitTime.TryGetValue(target, out float next) && Time.time < next) return false;
            _nextHitTime[target] = Time.time + cooldown;
            Vector2 dir = (Vector2)(target.transform.position - transform.position);
            target.ApplyDamage(new DamageInfo(damage, dir, Team.Player, _knockback, BuilderClientId));
            return true;
        }

        /// <summary>Forget per-target cooldowns of dead or destroyed targets.</summary>
        protected void PruneHitTimers()
        {
            if (_nextHitTime.Count == 0) return;
            List<Health> dead = null;
            foreach (var kv in _nextHitTime)
                if (!kv.Key || !kv.Key.IsAlive) (dead ??= new List<Health>()).Add(kv.Key);
            if (dead != null) foreach (var h in dead) _nextHitTime.Remove(h);
        }

        /// <summary>Remove the trap from the occupancy grid early (e.g. a spent bear trap frees its cell).</summary>
        protected void ReleaseCells() => TrapRegistry.Unregister(this);

        /// <summary>Set the alpha of every renderer (fades).</summary>
        protected void FadeOut(float duration, float delay)
        {
            foreach (var r in _renderers) if (r) Tween.Alpha(r, 0f, duration, startDelay: delay);
        }

        private void OnLevelValueChanged(byte previous, byte value)
        {
            ApplyLevelVisual(value, value > previous);
            LevelChanged?.Invoke(this, value);
        }

        private void ApplyLevelVisual(int level, bool punch)
        {
            if (!_definition) return;
            var stats = _definition.Stats(level);
            Color tint = stats.Tint.a > 0f ? stats.Tint : Color.white;
            for (int i = 0; i < _renderers.Length; i++)
                if (_renderers[i]) _renderers[i].color = _baseColors[i] * tint;
            float scale = stats.Scale > 0f ? stats.Scale : 1f;
            Tween.StopAll(Visual);
            Visual.localScale = _visualBaseScale * scale;
            if (punch) Tween.PunchScale(Visual, new ShakeSettings(Vector3.one * 0.15f, 0.3f));
        }
    }
}
