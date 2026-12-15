using System.Collections.Generic;
using LastDescent.Boss;
using LastDescent.Core;
using LastDescent.FX;
using UnityEngine;

namespace LastDescent.Audio
{
    /// <summary>
    /// Plays <see cref="SoundCue"/>s from a pool of AudioSources. One per scene. Listens to:
    /// <list type="bullet">
    /// <item><see cref="SoundEvents"/> (explicit sounds, e.g. UI clicks).</item>
    /// <item><see cref="FXEvents.PixelFxRequested"/>: each pixel effect gets its sound (<see cref="ForPixelFx"/>), so slashes,
    /// shots, explosions, heals and pickups are heard on every machine that sees them.</item>
    /// <item><see cref="GameEvents"/>: shard collected, a player downed, run won/lost; the boss intro roar.</item>
    /// <item>The local player's <see cref="Health"/> (hurt, revived) and <see cref="Wallet"/> (gold in = coin, out = buy).</item>
    /// </list>
    /// Clips are CC0 (Kenney audio packs, Juhani Junkala chiptunes); see Assets/_Project/Audio/CREDITS.txt.
    /// </summary>
    public class AudioService : SceneSingleton<AudioService>
    {
        [SerializeField] private SoundLibrary _library;
        [SerializeField, Min(1)] private int _initialSources = 12;
        [SerializeField, Min(1)] private int _maxSources = 32;

        private readonly List<AudioSource> _sources = new();
        private readonly CueCooldown _cooldown = new();
        private int _next;
        private Health _localHealth;
        private Wallet _localWallet;

        /// <summary>Resources path of the shared library, used when the prefab's reference is missing.</summary>
        public const string LibraryResource = "Audio/SoundLibrary";

        /// <inheritdoc/>
        protected override void Awake()
        {
            base.Awake();
            if (!_library) _library = Resources.Load<SoundLibrary>(LibraryResource);
            for (int i = 0; i < _initialSources; i++) CreateSource();
        }

        private void OnEnable()
        {
            SoundEvents.IdRequested += OnIdRequested;
            SoundEvents.CueRequested += OnCueRequested;
            GameEvents.ShardCollected += OnShardCollected;
            GameEvents.PlayerDowned += OnPlayerDowned;
            GameEvents.RunEnded += OnRunEnded;
            GameEvents.LocalPlayerSpawned += OnLocalPlayerSpawned;
            FXEvents.PixelFxRequested += OnPixelFx;
            BossEncounter.IntroStarted += OnBossIntro;
        }

        private void OnDisable()
        {
            SoundEvents.IdRequested -= OnIdRequested;
            SoundEvents.CueRequested -= OnCueRequested;
            GameEvents.ShardCollected -= OnShardCollected;
            GameEvents.PlayerDowned -= OnPlayerDowned;
            GameEvents.RunEnded -= OnRunEnded;
            GameEvents.LocalPlayerSpawned -= OnLocalPlayerSpawned;
            FXEvents.PixelFxRequested -= OnPixelFx;
            BossEncounter.IntroStarted -= OnBossIntro;
            BindLocalPlayer(null);
        }

        /// <summary>Play the cue for <paramref name="id"/>. Returns the source used, or null.</summary>
        public AudioSource Play(SoundId id, Vector2 position) => _library ? Play(_library.Get(id), position) : null;

        /// <summary>Play <paramref name="cue"/> at a world position. Returns the source used, or null.</summary>
        public AudioSource Play(SoundCue cue, Vector2 position)
        {
            if (!cue || !cue.HasClips) return null;
            if (!_cooldown.TryConsume(cue, Time.unscaledTime, cue.Cooldown)) return null;
            var clip = cue.PickClip();
            if (!clip) return null;

            var src = TakeSource();
            src.transform.position = new Vector3(position.x, position.y, 0f);
            src.clip = clip;
            src.volume = cue.PickVolume() * PlayerOptions.Sfx;
            src.pitch = cue.PickPitch();
            src.spatialBlend = cue.Spatial ? 1f : 0f;
            src.minDistance = cue.MinDistance;
            src.maxDistance = cue.MaxDistance;
            src.outputAudioMixerGroup = cue.Output;
            src.Play();
            return src;
        }

        private void OnIdRequested(SoundId id, Vector2 position) => Play(id, position);
        private void OnCueRequested(SoundCue cue, Vector2 position) => Play(cue, position);

        private void OnShardCollected(int index, int total) => Play(SoundId.ShardCollect, ListenerPosition());

        private void OnPlayerDowned(GameObject player) =>
            Play(SoundId.PlayerDown, player ? (Vector2)player.transform.position : ListenerPosition());

        private void OnRunEnded(bool victory) => Play(victory ? SoundId.Victory : SoundId.Defeat, ListenerPosition());

        private void OnBossIntro(Vector2 where, float seconds) => Play(SoundId.BossRoar, where);

        private void OnPixelFx(string id, Vector2 position)
        {
            var sound = ForPixelFx(id);
            if (sound != SoundId.None) Play(sound, position);
        }

        /// <summary>The sound for a <see cref="PixelFxId"/> effect (<see cref="SoundId.None"/> = silent).</summary>
        public static SoundId ForPixelFx(string id) => id switch
        {
            PixelFxId.SwordSlash or PixelFxId.SpinSlash or PixelFxId.HeavyCleave or PixelFxId.Thrust
                or PixelFxId.ClawSwipe or PixelFxId.DashStrike => SoundId.Swing,
            PixelFxId.HitSpark or PixelFxId.CritHit or PixelFxId.BulletImpact or PixelFxId.BluntHit => SoundId.Hit,
            PixelFxId.MuzzlePistol => SoundId.Shoot,
            PixelFxId.MuzzleShotgun => SoundId.ShootHeavy,
            PixelFxId.SmallExplosion or PixelFxId.DarkExplosion or PixelFxId.Implosion => SoundId.Explosion,
            PixelFxId.GroundSlam or PixelFxId.Quake or PixelFxId.HeavyLanding => SoundId.Slam,
            PixelFxId.AcidSplash => SoundId.Splash,
            PixelFxId.CollectBurst => SoundId.Pickup,
            PixelFxId.Heal => SoundId.Heal,
            PixelFxId.SoulRise or PixelFxId.Poof or PixelFxId.DissolveBurn => SoundId.EnemyDeath,
            PixelFxId.SummonRise or PixelFxId.SpawnPortal or PixelFxId.RuneCircle or PixelFxId.MagicCircleCast
                or PixelFxId.DivineShield => SoundId.Magic,
            PixelFxId.Thorns or PixelFxId.RootSnare => SoundId.TrapTrigger,
            _ => SoundId.None,
        };

        // ---------------- Local player (hurt, revive, gold) ----------------

        private void OnLocalPlayerSpawned(GameObject player) => BindLocalPlayer(player);

        private void BindLocalPlayer(GameObject player)
        {
            if (_localHealth) { _localHealth.Damaged -= OnLocalDamaged; _localHealth.Revived -= OnLocalRevived; }
            if (_localWallet) _localWallet.Changed -= OnLocalWallet;
            _localHealth = player ? player.GetComponent<Health>() : null;
            _localWallet = player ? player.GetComponent<Wallet>() : null;
            if (_localHealth) { _localHealth.Damaged += OnLocalDamaged; _localHealth.Revived += OnLocalRevived; }
            if (_localWallet) _localWallet.Changed += OnLocalWallet;
        }

        private void OnLocalDamaged(Health health, DamageInfo info) => Play(SoundId.PlayerHurt, health.transform.position);

        private void OnLocalRevived(Health health) => Play(SoundId.Revive, health.transform.position);

        private void OnLocalWallet(Currency currency, int value, int delta)
        {
            if (currency != Currency.Gold || delta == 0) return;
            Play(delta > 0 ? SoundId.Coin : SoundId.Buy, ListenerPosition());
        }

        private static Vector2 ListenerPosition() => Camera.main ? (Vector2)Camera.main.transform.position : Vector2.zero;

        private AudioSource TakeSource()
        {
            foreach (var s in _sources) if (!s.isPlaying) return s;
            if (_sources.Count < _maxSources) return CreateSource();
            var stolen = _sources[_next];
            _next = (_next + 1) % _sources.Count;
            stolen.Stop();
            return stolen;
        }

        private AudioSource CreateSource()
        {
            var go = new GameObject($"SFX {_sources.Count}");
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.dopplerLevel = 0f;
            _sources.Add(src);
            return src;
        }
    }
}
