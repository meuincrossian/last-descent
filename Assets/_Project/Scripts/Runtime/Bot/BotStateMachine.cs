using LastDescent.Core;

namespace LastDescent.Bot
{
    /// <summary>What the bot is trying to do.</summary>
    public enum BotState : byte
    {
        /// <summary>Waiting (start delay, downed, run over).</summary>
        Idle = 0,
        /// <summary>Walk behind the partner, about 3 s along their path.</summary>
        Follow = 1,
        /// <summary>Hold fire on the nearest enemy, staying near the partner or the zone.</summary>
        Fight = 2,
        /// <summary>Defender: stand on the active corridor's center line.</summary>
        Defend = 3,
        /// <summary>Defender: place a trap on a free cell near the center line.</summary>
        BuildTraps = 4,
        /// <summary>Attacker: move toward enemies / the spawn pillar.</summary>
        Push = 5,
        /// <summary>Attacker: an enemy is too close; back off while firing.</summary>
        Kite = 6,
        /// <summary>Walk to a chest and press Interact.</summary>
        Loot = 7,
        /// <summary>Boss room: stand next to the downed partner.</summary>
        Revive = 8,
        /// <summary>Boss room: shoot the boss.</summary>
        AttackBoss = 9,
        /// <summary>Boss room (Defender): break the nearest armor pylon.</summary>
        AttackPylon = 10,
    }

    /// <summary>A snapshot of what the bot knows this tick. Filled by <see cref="BotSenses"/>; plain data for tests.</summary>
    public struct BotPerception
    {
        /// <summary>Seconds since the bot spawned.</summary>
        public float TimeAlive;
        /// <summary>Current run phase.</summary>
        public RoundPhase Phase;
        /// <summary>The bot's role.</summary>
        public PlayerRole Role;
        /// <summary>Bot is alive.</summary>
        public bool SelfAlive;
        /// <summary>A partner exists.</summary>
        public bool HasPartner;
        /// <summary>The partner is down (dead / waiting for revive).</summary>
        public bool PartnerDowned;
        /// <summary>Distance to the nearest living enemy (float.MaxValue if none seen).</summary>
        public float NearestEnemyDistance;
        /// <summary>A usable interactable (chest) is close.</summary>
        public bool InteractableNear;
        /// <summary>An active BuildZone exists.</summary>
        public bool HasActiveZone;
        /// <summary>Scrap is enough to try a trap and the build cooldown is over.</summary>
        public bool CanBuild;
        /// <summary>A free trap cell was found.</summary>
        public bool HasTrapCell;
        /// <summary>A boss target is visible.</summary>
        public bool BossVisible;
        /// <summary>A living armor pylon is visible.</summary>
        public bool PylonVisible;
    }

    /// <summary>Distances and timings the state machine compares against.</summary>
    public struct BotThresholds
    {
        /// <summary>Seconds before the bot starts acting (the prototype's "runs after ~3 seconds").</summary>
        public float StartDelay;
        /// <summary>Enemies closer than this start a fight.</summary>
        public float AggroRadius;
        /// <summary>Attacker kites when an enemy is closer than this.</summary>
        public float KiteDistance;
        /// <summary>Defender stops building to fight enemies closer than this.</summary>
        public float DefendFightRadius;

        /// <summary>Default values (match <see cref="BotSettings"/> defaults).</summary>
        public static BotThresholds Default => new()
        { StartDelay = 3f, AggroRadius = 7f, KiteDistance = 2.5f, DefendFightRadius = 4.5f };
    }

    /// <summary>
    /// Pure decision logic: picks a <see cref="BotState"/> from a <see cref="BotPerception"/>.
    /// Priorities (top wins): idle rules → revive → boss room → role behaviour → follow.
    /// </summary>
    public class BotStateMachine
    {
        private readonly BotThresholds _t;

        /// <summary>Current state.</summary>
        public BotState Current { get; private set; } = BotState.Idle;

        /// <summary>Create with thresholds.</summary>
        public BotStateMachine(BotThresholds thresholds) => _t = thresholds;

        /// <summary>Re-evaluate and store the new state. Returns true if it changed.</summary>
        public bool Tick(in BotPerception p)
        {
            var next = Decide(p, _t);
            if (next == Current) return false;
            Current = next;
            return true;
        }

        /// <summary>The state the bot should be in for <paramref name="p"/>.</summary>
        public static BotState Decide(in BotPerception p, in BotThresholds t)
        {
            if (!p.SelfAlive || p.TimeAlive < t.StartDelay) return BotState.Idle;
            if (p.Phase == RoundPhase.Victory || p.Phase == RoundPhase.Defeat) return BotState.Idle;

            if (p.Phase == RoundPhase.Round4Boss) return DecideBoss(p, t);

            switch (p.Role)
            {
                case PlayerRole.Defender when p.HasActiveZone: return DecideDefender(p, t);
                case PlayerRole.Attacker when IsSplitPhase(p.Phase): return DecideAttacker(p, t);
                default: return DecideTogether(p, t);
            }
        }

        private static BotState DecideBoss(in BotPerception p, in BotThresholds t)
        {
            if (p.HasPartner && p.PartnerDowned) return BotState.Revive;
            if (p.Role == PlayerRole.Defender && p.PylonVisible) return BotState.AttackPylon;
            if (p.BossVisible) return BotState.AttackBoss;
            if (p.PylonVisible) return BotState.AttackPylon;
            return p.NearestEnemyDistance <= t.AggroRadius ? BotState.Fight : BotState.Follow;
        }

        private static BotState DecideDefender(in BotPerception p, in BotThresholds t)
        {
            if (p.NearestEnemyDistance <= t.DefendFightRadius) return BotState.Fight;
            if (p.CanBuild && p.HasTrapCell) return BotState.BuildTraps;
            return BotState.Defend;
        }

        private static BotState DecideAttacker(in BotPerception p, in BotThresholds t)
        {
            if (p.NearestEnemyDistance <= t.KiteDistance) return BotState.Kite;
            if (p.InteractableNear && p.NearestEnemyDistance > t.AggroRadius) return BotState.Loot;
            return BotState.Push;
        }

        private static BotState DecideTogether(in BotPerception p, in BotThresholds t)
        {
            // No looting here: shared chests and the trader belong to the human.
            if (p.NearestEnemyDistance <= t.AggroRadius) return BotState.Fight;
            return p.HasPartner ? BotState.Follow : BotState.Idle;
        }

        /// <summary>Phases where Attacker and Defender are apart.</summary>
        public static bool IsSplitPhase(RoundPhase phase) =>
            phase == RoundPhase.RoleSplit || phase == RoundPhase.Round2Medium || phase == RoundPhase.Round3Hard;
    }
}
