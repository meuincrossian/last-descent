using System;
using System.Collections.Generic;
using LastDescent.Core;

namespace LastDescent.Enemies
{
    /// <summary>
    /// Decides WHAT to spawn and WHEN for one pillar mode. Pure C# (no Unity time), so the
    /// pillar just feeds it delta time and its alive count; tests do the same.
    /// </summary>
    public abstract class SpawnProgram
    {
        /// <summary>True once nothing more will be spawned.</summary>
        public abstract bool IsComplete { get; }

        /// <summary>Advance by <paramref name="dt"/>; add the enemies to spawn now to <paramref name="spawns"/>.</summary>
        /// <param name="alive">Enemies from this pillar still alive (including pending telegraphs).</param>
        public abstract void Tick(float dt, int alive, List<EnemyDefinition> spawns);
    }

    /// <summary>Room fight: pre-composed waves; each starts after the previous one is cleared plus a delay.</summary>
    public sealed class RoomEncounterProgram : SpawnProgram
    {
        private readonly List<List<EnemyDefinition>> _waves;
        private readonly float _delayBetweenWaves;
        private readonly int _nextWaveAtAlive;
        private float _timer;
        private int _next;

        /// <summary>Waves in spawn order.</summary>
        public IReadOnlyList<List<EnemyDefinition>> Waves => _waves;
        /// <summary>Index of the next wave to spawn.</summary>
        public int NextWave => _next;
        /// <inheritdoc/>
        public override bool IsComplete => _next >= _waves.Count;

        /// <summary>Create from composed waves.</summary>
        public RoomEncounterProgram(List<List<EnemyDefinition>> waves, float firstWaveDelay, float delayBetweenWaves, int nextWaveAtAlive)
        {
            _waves = waves ?? new List<List<EnemyDefinition>>();
            _timer = firstWaveDelay;
            _delayBetweenWaves = delayBetweenWaves;
            _nextWaveAtAlive = nextWaveAtAlive;
        }

        /// <summary>Compose every wave of <paramref name="def"/> now (randomised per run).</summary>
        public static RoomEncounterProgram FromDefinition(EncounterDefinition def, Random rng)
        {
            var waves = new List<List<EnemyDefinition>>();
            foreach (var w in def.Waves)
                if (w) waves.Add(WaveComposer.Compose(w.Entries, w.Budget, w.MaxCount, rng));
            return new RoomEncounterProgram(waves, def.FirstWaveDelay, def.DelayBetweenWaves, def.NextWaveAtAlive);
        }

        /// <inheritdoc/>
        public override void Tick(float dt, int alive, List<EnemyDefinition> spawns)
        {
            if (IsComplete) return;
            if (_next > 0 && alive > _nextWaveAtAlive) { _timer = _delayBetweenWaves; return; }
            _timer -= dt;
            if (_timer > 0f) return;
            spawns.AddRange(_waves[_next]);
            _next++;
            _timer = _delayBetweenWaves;
        }
    }

    /// <summary>Timer-driven bursts with a ramping interval and an alive cap (corridor pressure).</summary>
    public class TrickleProgram : SpawnProgram
    {
        private readonly IReadOnlyList<WaveEntry> _pool;
        /// <summary>Timing settings.</summary>
        protected readonly TrickleSettings Settings;
        /// <summary>Random source.</summary>
        protected readonly Random Rng;
        private float _timer;

        /// <summary>Enemies spawned so far.</summary>
        public int Spawned { get; private set; }
        /// <inheritdoc/>
        public override bool IsComplete => Settings.TotalCount >= 0 && Spawned >= Settings.TotalCount;

        /// <summary>Create a trickle.</summary>
        public TrickleProgram(IReadOnlyList<WaveEntry> pool, TrickleSettings settings, Random rng)
        {
            _pool = pool ?? Array.Empty<WaveEntry>();
            Settings = settings ?? new TrickleSettings();
            Rng = rng;
            _timer = Settings.StartDelay;
        }

        /// <summary>Seconds until the next burst, given progress so far.</summary>
        public virtual float CurrentInterval()
        {
            if (Settings.TotalCount <= 0) return Settings.StartInterval;
            float t = Math.Min(1f, Spawned / (float)Settings.TotalCount);
            return Settings.StartInterval + (Settings.EndInterval - Settings.StartInterval) * t;
        }

        /// <summary>Size of the next burst before caps.</summary>
        protected virtual int NextBurst() =>
            Rng.Next(Math.Max(1, Settings.MinBurst), Math.Max(Settings.MinBurst, Settings.MaxBurst) + 1);

        /// <summary>Alive cap.</summary>
        public virtual int MaxAlive => Settings.MaxAlive;

        /// <inheritdoc/>
        public override void Tick(float dt, int alive, List<EnemyDefinition> spawns)
        {
            if (IsComplete) return;
            _timer -= dt;
            if (_timer > 0f) return;

            int room = MaxAlive - alive;
            if (room <= 0) return; // wait until the corridor thins out
            int burst = Math.Min(room, NextBurst());
            if (Settings.TotalCount >= 0) burst = Math.Min(burst, Settings.TotalCount - Spawned);

            for (int i = 0; i < burst; i++)
            {
                var pick = WeightedRandom.Pick(_pool, e => e != null && e.Enemy ? e.Weight : 0f, Rng);
                if (pick == null) break;
                spawns.Add(pick.Enemy);
                Spawned++;
            }
            _timer = CurrentInterval();
        }
    }

    /// <summary>Endless boss-room trickle whose pace rises with <see cref="Level"/>.</summary>
    public sealed class BossPylonProgram : TrickleProgram
    {
        private readonly float _intervalScale;
        private readonly int _burstPerLevel;
        private readonly int _maxAlivePerLevel;

        /// <summary>Pressure level (0 = base).</summary>
        public int Level { get; private set; }
        /// <inheritdoc/>
        public override bool IsComplete => false;

        /// <summary>Create a pylon program.</summary>
        public BossPylonProgram(IReadOnlyList<WaveEntry> pool, TrickleSettings settings, float intervalScalePerLevel,
            int burstPerLevel, int maxAlivePerLevel, Random rng) : base(pool, settings, rng)
        {
            _intervalScale = intervalScalePerLevel;
            _burstPerLevel = burstPerLevel;
            _maxAlivePerLevel = maxAlivePerLevel;
        }

        /// <summary>From data.</summary>
        public static BossPylonProgram FromDefinition(BossPylonDefinition def, Random rng) =>
            new(def.Pool, def.Trickle, def.IntervalScalePerLevel, def.BurstPerLevel, def.MaxAlivePerLevel, rng);

        /// <summary>Raise or lower the pressure.</summary>
        public void SetLevel(int level) => Level = Math.Max(0, level);

        /// <inheritdoc/>
        public override float CurrentInterval() => Settings.StartInterval * (float)Math.Pow(_intervalScale, Level);
        /// <inheritdoc/>
        protected override int NextBurst() => base.NextBurst() + _burstPerLevel * Level;
        /// <inheritdoc/>
        public override int MaxAlive => Settings.MaxAlive + _maxAlivePerLevel * Level;
    }
}
