using System.Collections.Generic;
using LastDescent.Core;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Bot
{
    /// <summary>
    /// Server-side decision layer of the AI teammate. Every think tick it refreshes <see cref="BotSenses"/>,
    /// lets <see cref="BotStateMachine"/> pick a state, runs that state's behaviour and writes the result into
    /// <see cref="BotIntent"/>. Reflexes (potion, dodge) run on top of any state.
    /// Runs only on the server, and only when <see cref="BotMarker.IsBot"/> is set.
    /// </summary>
    [RequireComponent(typeof(BotIntent))]
    public class BotBrain : MonoBehaviour
    {
        private const float TrailInterval = 0.2f;
        private const float InteractRetry = 1f;

        [SerializeField] private BotSettings _settings;

        private BotIntent _intent;
        private BotMarker _marker;
        private IPlayerAvatar _avatar;
        private Health _health;
        private Wallet _wallet;
        private LastDescent.Player.WeaponHolder _holder;

        private BotSenses _senses;
        private BotNavigator _nav;
        private BotStateMachine _fsm;
        private BreadcrumbTrail _trail;

        private readonly List<Vector2Int> _trapCells = new();
        private readonly HashSet<Component> _usedInteractables = new();
        private BuildZone _trapZone;
        private Vector2 _trapCell;
        private bool _hasTrapCell;
        private int _slotIndex;

        private RoundPhase _phase = RoundPhase.Lobby;
        private float _spawnTime, _nextThink, _nextPotion, _nextDodge, _nextBuild, _nextInteract, _nextSticky, _nextNet;
        private Vector2? _goal;
        private float _goalStop;
        private Vector2 _manualMove;
        private bool _running;

        /// <summary>Current state (for the debug overlay).</summary>
        public BotState State => _fsm?.Current ?? BotState.Idle;

        private void Awake()
        {
            _intent = GetComponent<BotIntent>();
            _marker = GetComponent<BotMarker>();
            _avatar = GetComponent<IPlayerAvatar>();
            _health = _avatar?.Health ? _avatar.Health : GetComponent<Health>();
            _wallet = _avatar?.Wallet ? _avatar.Wallet : GetComponent<Wallet>();
            _holder = GetComponent<LastDescent.Player.WeaponHolder>();
            if (!_settings) _settings = ScriptableObject.CreateInstance<BotSettings>();

            _senses = new BotSenses(gameObject, _settings);
            _nav = new BotNavigator(_settings);
            _fsm = new BotStateMachine(_settings.ToThresholds());
            _trail = new BreadcrumbTrail(TrailInterval, _settings.FollowDelay + 2f);
        }

        private void OnEnable()
        {
            _spawnTime = Time.time;
            GameEvents.PhaseChanged += OnPhaseChanged;
        }

        private void OnDisable()
        {
            GameEvents.PhaseChanged -= OnPhaseChanged;
            if (_intent) _intent.ReleaseAll();
        }

        private void OnPhaseChanged(RoundPhase previous, RoundPhase current)
        {
            _phase = current;
            _trail.Clear();
        }

        private void Update()
        {
            if (!ShouldRun())
            {
                if (_running) { _intent.ReleaseAll(); _running = false; }
                return;
            }
            if (!_running) { _running = true; _spawnTime = Time.time; }

            if (_senses.Partner != null && _senses.Partner.gameObject)
                _trail.Record(Time.time, _senses.Partner.gameObject.transform.position);

            if (Time.time >= _nextThink)
            {
                _nextThink = Time.time + _settings.ThinkInterval;
                Think();
            }
            Steer();
        }

        private bool ShouldRun()
        {
            var nm = NetworkManager.Singleton;
            return nm && nm.IsServer && _marker && _marker.IsSpawned && _marker.IsBot;
        }

        // ---------------------------------------------------------------- think

        private void Think()
        {
            _avatar ??= GetComponent<IPlayerAvatar>();
            _senses.Refresh(_avatar, _phase, _usedInteractables);
            RefreshTrapCell();

            var p = BuildPerception();
            _fsm.Tick(p);

            _goal = null; _manualMove = Vector2.zero;
            _intent.SetFire(false);
            if (p.SelfAlive) RunState(_fsm.Current);
            if (p.SelfAlive && _fsm.Current != BotState.Idle) Reflexes();
        }

        private BotPerception BuildPerception()
        {
            var partner = _senses.Partner;
            return new BotPerception
            {
                TimeAlive = Time.time - _spawnTime,
                Phase = _phase,
                Role = _avatar?.Role ?? PlayerRole.None,
                SelfAlive = !_health || _health.IsAlive,
                HasPartner = partner != null,
                PartnerDowned = partner?.Health && !partner.Health.IsAlive,
                NearestEnemyDistance = _senses.NearestEnemyDistance,
                InteractableNear = _senses.Interactable,
                HasActiveZone = _senses.ActiveZone,
                CanBuild = Time.time >= _nextBuild && Scrap >= _settings.MinScrapToBuild,
                HasTrapCell = _hasTrapCell,
                BossVisible = _senses.Boss,
                PylonVisible = _senses.NearestPylon,
            };
        }

        private int Scrap => _wallet ? _wallet.Get(Currency.Gold) : 0; // the Defender builds with gold
        private Vector2 Pos => transform.position;
        private Vector2 PartnerPos => _senses.Partner != null ? (Vector2)_senses.Partner.gameObject.transform.position : Pos;

        private void RunState(BotState state)
        {
            switch (state)
            {
                case BotState.Idle: break;
                case BotState.Follow: Follow(); break;
                case BotState.Fight: Fight(); break;
                case BotState.Defend: Defend(); break;
                case BotState.BuildTraps: BuildTrap(); break;
                case BotState.Push: Push(); break;
                case BotState.Kite: Kite(); break;
                case BotState.Loot: Loot(); break;
                case BotState.Revive: Revive(); break;
                case BotState.AttackBoss: Engage(_senses.Boss, structure: true); break;
                case BotState.AttackPylon: Engage(_senses.NearestPylon, 2.5f, structure: true); break;
            }
        }

        // ---------------------------------------------------------------- states

        private void Follow()
        {
            float dist = Vector2.Distance(Pos, PartnerPos);
            if (dist <= _settings.FollowStopDistance) { FireIfEnemyInRange(); return; }
            Vector2 target = dist > _settings.FollowDirectDistance
                ? PartnerPos
                : _trail.PositionAgo(Time.time, _settings.FollowDelay, PartnerPos);
            GoTo(target, _settings.FollowStopDistance * 0.5f);
            FireIfEnemyInRange();
        }

        private void Fight()
        {
            var e = _senses.NearestEnemy;
            if (!e) { Follow(); return; }

            bool together = _senses.Partner != null && !BotStateMachine.IsSplitPhase(_phase);
            if (together && Vector2.Distance(Pos, PartnerPos) > _settings.LeashDistance)
                GoTo(PartnerPos, _settings.FollowStopDistance);
            else if (_senses.ActiveZone && IsDefender && !_senses.ActiveZone.Contains(Pos))
                GoTo(CenterLinePoint(_senses.ActiveZone), 0.3f);
            else
                KeepRange(e.transform.position);

            Aim(e.transform.position);
            FireIfEnemyInRange();
        }

        private void Defend()
        {
            GoTo(CenterLinePoint(_senses.ActiveZone), 0.4f);
            FireIfEnemyInRange();
        }

        private void BuildTrap()
        {
            if (!_hasTrapCell) { Defend(); return; }
            _intent.SetPointer(_trapCell);
            if (Vector2.Distance(Pos, _trapCell) > 1.5f) { GoTo(_trapCell, 1f); return; }

            int[] slots = _settings.TrapSlots;
            int slot = slots != null && slots.Length > 0 ? slots[_slotIndex++ % slots.Length] : 1;
            _intent.SelectSlot(slot);
            _intent.PressPrimary();
            _intent.SelectSlot(1); // back to the weapon at once: placement mode blocks attacks
            // Whether it succeeded or not, don't retry the same cell (Traps decides; the bot just asks).
            _trapCells.Add(TrapCellPicker.CellOf(_trapCell, _settings.CellSize, _settings.GridOrigin));
            _hasTrapCell = false;
            _nextBuild = Time.time + _settings.BuildInterval;
        }

        private void Push()
        {
            var e = _senses.NearestEnemy;
            if (e && _senses.NearestEnemyDistance <= _settings.AggroRadius)
            {
                KeepRange(e.transform.position);
                Aim(e.transform.position);
            }
            else if (e) GoTo(e.transform.position, _settings.PreferredRange);
            else if (_senses.RunningSpawner) GoTo(_senses.RunningSpawner.position, _settings.PreferredRange);
            else GoTo(Pos + Vector2.right * 6f, 0.5f); // rooms run left to right
            FireIfEnemyInRange();
        }

        private void Kite()
        {
            var e = _senses.NearestEnemy;
            if (!e) return;
            _manualMove = _nav.SteerAway(Pos, e.transform.position);
            Aim(e.transform.position);
            _intent.SetFire(true);
        }

        private void Loot()
        {
            var it = _senses.Interactable;
            if (!it) return;
            Vector2 target = it.transform.position;
            if (Vector2.Distance(Pos, target) > _settings.InteractDistance) { GoTo(target, _settings.InteractDistance * 0.8f); return; }
            if (Time.time < _nextInteract) return;
            _intent.PressInteract();
            _nextInteract = Time.time + InteractRetry;
            _usedInteractables.Add(it); // one try per chest
        }

        private void Revive()
        {
            GoTo(PartnerPos, _settings.ReviveDistance);
            FireIfEnemyInRange();
        }

        private void Engage(Health target, float range = -1f, bool structure = false)
        {
            if (!target) { Fight(); return; }
            Vector2 t = target.transform.position;
            if (IsMelee) GoTo(t, Mathf.Min(0.9f, AttackRange * 0.6f)); // a dagger has to touch the pylon
            else if (range > 0f) GoTo(t, Mathf.Min(range, AttackRange * 0.8f));
            else KeepRange(t);
            Aim(t);
            // Pylons and the boss are big: their colliders reach well past their pivot.
            float reach = AttackRange + (structure ? 1f : 0f);
            float distance = Vector2.Distance(Pos, t);
            _intent.SetFire(distance <= reach);
            if (structure && IsDefender) UseGadgets(distance);
        }

        // Boss fight, Defender: sticky bomb on the target now and then, slow net when the boss is close.
        private void UseGadgets(float distance)
        {
            if (distance > 6f) return;
            if (Time.time >= _nextNet && _senses.Boss && Vector2.Distance(Pos, _senses.Boss.transform.position) < 4f)
            {
                _nextNet = Time.time + 12f;
                _intent.SelectSlot(4);
                _intent.PressPrimary();
                return;
            }
            if (Time.time >= _nextSticky)
            {
                _nextSticky = Time.time + 5f;
                _intent.SelectSlot(3);
                _intent.PressPrimary();
            }
        }

        // ---------------------------------------------------------------- reflexes

        private void Reflexes()
        {
            if (_health && _health.Fraction < _settings.PotionHealthFraction && Time.time >= _nextPotion)
            {
                _intent.PressUsePotion();
                _nextPotion = Time.time + _settings.PotionCooldown;
            }

            var shot = _senses.IncomingProjectile;
            if (shot && Time.time >= _nextDodge)
            {
                Vector2 v = shot.linearVelocity;
                Vector2 side = new Vector2(-v.y, v.x).normalized;
                if (Vector2.Dot(side, Pos - shot.position) < 0f) side = -side; // roll away from the line
                _manualMove = _nav.SteerDirection(Pos, side);
                _goal = null;
                _intent.SetMove(_manualMove);
                _intent.PressDodge();
                _nextDodge = Time.time + _settings.DodgeCooldown;
            }
        }

        // ---------------------------------------------------------------- helpers

        private bool IsDefender => _avatar != null && _avatar.Role == PlayerRole.Defender;

        private void GoTo(Vector2 goal, float stop)
        {
            _goal = goal;
            _goalStop = stop;
        }

        private void KeepRange(Vector2 enemy)
        {
            float d = Vector2.Distance(Pos, enemy);
            if (IsMelee) { GoTo(enemy, AttackRange * 0.6f); return; } // melee closes in instead of kiting
            if (d > _settings.PreferredRange) GoTo(enemy, _settings.PreferredRange);
            else if (d < _settings.KiteDistance) _manualMove = _nav.SteerAway(Pos, enemy);
            else
            {
                // Circle-strafe slowly so the bot is not a sitting target.
                Vector2 to = (enemy - Pos).normalized;
                _manualMove = _nav.SteerDirection(Pos, new Vector2(-to.y, to.x)) * 0.5f;
            }
        }

        private void Aim(Vector2 at) => _intent.SetPointer(at);

        /// <summary>Reach of the weapon in hand: melee range for blades, gun range capped by FireRange.</summary>
        private float AttackRange
        {
            get
            {
                var d = _holder ? _holder.ActiveDefinition : null;
                if (!d) return _settings.FireRange;
                return d.IsRanged ? Mathf.Min(_settings.FireRange, d.Range) : d.Range;
            }
        }

        private bool IsMelee => _holder && _holder.ActiveDefinition && !_holder.ActiveDefinition.IsRanged;

        private void FireIfEnemyInRange()
        {
            bool inRange = _senses.NearestEnemy && _senses.NearestEnemyDistance <= AttackRange + (IsMelee ? 0.4f : 0f);
            if (inRange) Aim(_senses.NearestEnemy.transform.position);
            _intent.SetFire(inRange);
        }

        private Vector2 CenterLinePoint(BuildZone zone)
        {
            Rect r = BotSenses.ZoneRect(zone);
            if (r.width <= 0f) return Pos;
            return new Vector2(Mathf.Clamp(Pos.x, r.xMin + 0.5f, r.xMax - 0.5f), r.center.y);
        }

        private void RefreshTrapCell()
        {
            var zone = _senses.ActiveZone;
            if (zone != _trapZone) { _trapZone = zone; _trapCells.Clear(); _hasTrapCell = false; }
            if (!zone || !IsDefender || _hasTrapCell) return;

            _hasTrapCell = TrapCellPicker.TryPick(BotSenses.ZoneRect(zone), _settings.CellSize, _settings.GridOrigin, Pos,
                _trapCells, _settings.TrapSpacing, _settings.MaxRowsFromCenter, out _trapCell);
            if (_hasTrapCell && Physics2D.OverlapPoint(_trapCell, LayerMask.GetMask(Layers.Trap)))
            {
                // Someone already built here: remember it and pick again next tick.
                _trapCells.Add(TrapCellPicker.CellOf(_trapCell, _settings.CellSize, _settings.GridOrigin));
                _hasTrapCell = false;
            }
        }

        private void Steer()
        {
            Vector2 move = _goal.HasValue ? _nav.SteerTo(Pos, _goal.Value, _goalStop, Time.time) : _manualMove;
            _intent.SetMove(move);
        }
    }
}
