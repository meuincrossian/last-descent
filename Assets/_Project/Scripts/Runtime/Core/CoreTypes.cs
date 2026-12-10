using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Core
{
    /// <summary>Which side an entity fights for. Damage is never applied to the same team.</summary>
    public enum Team : byte { Neutral = 0, Player = 1, Enemy = 2 }

    /// <summary>Player role. Both players are <see cref="None"/> until the role split at the start of round 2.</summary>
    public enum PlayerRole : byte { None = 0, Attacker = 1, Defender = 2 }

    /// <summary>Phases of one run, in order. Driven by the Flow system.</summary>
    public enum RoundPhase : byte
    {
        Lobby = 0,
        Round1Easy = 1,
        RoleSplit = 2,
        Round2Medium = 3,
        Round3Hard = 4,
        Reunion = 5,
        Trader = 6,
        BossVestibule = 7,
        Round4Boss = 8,
        Victory = 9,
        Defeat = 10,
    }

    /// <summary>One hit. Serializable so it can travel in RPCs.</summary>
    public struct DamageInfo : INetworkSerializable
    {
        /// <summary>Raw damage before the target's modifiers.</summary>
        public float Amount;
        /// <summary>Normalised direction from attacker to target (used for knockback and FX).</summary>
        public Vector2 Direction;
        /// <summary>Impulse applied to the target's Rigidbody2D.</summary>
        public float Knockback;
        /// <summary>Team of whoever dealt the hit.</summary>
        public Team SourceTeam;
        /// <summary>Client id of the player that dealt the hit, or <see cref="NoOwner"/>.</summary>
        public ulong SourceClientId;
        /// <summary>Critical hits get bigger FX.</summary>
        public bool IsCritical;

        /// <summary>Marker for hits not caused by a player (enemies, traps owned by the world).</summary>
        public const ulong NoOwner = ulong.MaxValue;

        /// <summary>Convenience constructor.</summary>
        public DamageInfo(float amount, Vector2 direction, Team sourceTeam, float knockback = 0f,
            ulong sourceClientId = NoOwner, bool isCritical = false)
        {
            Amount = amount;
            Direction = direction.sqrMagnitude > 0f ? direction.normalized : Vector2.zero;
            Knockback = knockback;
            SourceTeam = sourceTeam;
            SourceClientId = sourceClientId;
            IsCritical = isCritical;
        }

        /// <inheritdoc/>
        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref Amount);
            s.SerializeValue(ref Direction);
            s.SerializeValue(ref Knockback);
            s.SerializeValue(ref SourceTeam);
            s.SerializeValue(ref SourceClientId);
            s.SerializeValue(ref IsCritical);
        }
    }

    /// <summary>Anything that can take damage.</summary>
    public interface IDamageable
    {
        /// <summary>Team of this entity.</summary>
        Team Team { get; }
        /// <summary>False once dead.</summary>
        bool IsAlive { get; }
        /// <summary>World transform (for aiming, FX).</summary>
        Transform transform { get; }
        /// <summary>Apply a hit. Server only; ignored elsewhere.</summary>
        void ApplyDamage(in DamageInfo info);
    }

    /// <summary>Something a player can press Interact (E) on: chest, trader, shrine.</summary>
    public interface IInteractable
    {
        /// <summary>Short text for the prompt, e.g. "Open chest".</summary>
        string Prompt { get; }
        /// <summary>Whether <paramref name="interactor"/> may use it right now.</summary>
        bool CanInteract(GameObject interactor);
        /// <summary>Do it. Called on the server.</summary>
        void Interact(GameObject interactor);
    }

    /// <summary>Receives items from chests, shops and pickups (implemented by the player).</summary>
    public interface IItemReceiver
    {
        /// <summary>Try to give the item. Returns false if it cannot be held.</summary>
        bool TryReceive(ItemDefinition item);
    }

    /// <summary>Pooled objects get a callback when reused so they can reset state.</summary>
    public interface IPooled
    {
        /// <summary>Called right after the object is taken from the pool and activated.</summary>
        void OnTakenFromPool();
    }
}
