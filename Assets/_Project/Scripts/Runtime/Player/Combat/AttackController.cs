using System;
using LastDescent.Core;
using Unity.Netcode;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>
    /// Holding Fire (<see cref="IPlayerIntent.FireHeld"/>) attacks with the active weapon in the
    /// <see cref="AutoAim"/> direction. The driver sends a request; the server validates fire rate and energy,
    /// performs the attack (damage, authoritative projectiles) and tells every machine to play the feedback.
    /// </summary>
    [RequireComponent(typeof(WeaponHolder), typeof(AutoAim))]
    public class AttackController : PlayerAbility
    {
        [Tooltip("Max distance the server accepts between the client-sent origin and its own copy of the player.")]
        [SerializeField, Min(0.5f)] private float _originTolerance = 2f;

        private WeaponHolder _holder;
        private AutoAim _aim;
        private IAttackBlocker[] _blockers = System.Array.Empty<IAttackBlocker>();

        /// <summary>Raised on every machine after an attack happened. Args: aim direction, weapon data.</summary>
        public event Action<Vector2, WeaponDefinition> Attacked;

        /// <inheritdoc/>
        protected override void Awake()
        {
            base.Awake();
            _holder = GetComponent<WeaponHolder>();
            _aim = GetComponent<AutoAim>();
            _blockers = GetComponents<IAttackBlocker>();
        }

        private bool Blocked()
        {
            foreach (var b in _blockers) if (b.BlocksAttack) return true;
            return false;
        }

        private void Update()
        {
            if (!Avatar.IsDriver || Intent == null || !Intent.FireHeld || !Avatar.CanAct || Blocked()) return;
            var weapon = _holder.ActiveWeapon;
            if (weapon == null) return;
            double now = Time.timeAsDouble;
            if (!weapon.LocalIsReady(now, _holder.Energy)) return;
            weapon.LocalMarkFired(now);
            FireRpc((byte)_holder.ActiveSlot, transform.position, _aim.Direction);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void FireRpc(byte slot, Vector2 origin, Vector2 direction) => ServerFire(slot, origin, direction);

        private void ServerFire(int slot, Vector2 origin, Vector2 direction)
        {
            if (!Avatar.CanAct || slot != _holder.ActiveSlot) return;
            var weapon = _holder.GetWeapon(slot);
            if (weapon == null) return;
            if (!weapon.ServerTryConsume(Time.timeAsDouble, _holder.Energy)) return;
            if (!_holder.ServerSpendEnergy(weapon.Definition.EnergyCost)) return;

            if (((Vector2)transform.position - origin).sqrMagnitude > _originTolerance * _originTolerance)
                origin = transform.position;
            direction = direction.sqrMagnitude > 1e-6f ? direction.normalized : Vector2.right;
            int seed = UnityEngine.Random.Range(int.MinValue, int.MaxValue);

            weapon.ServerAttack(Context(origin, direction, seed));
            AttackFeedbackRpc((byte)slot, origin, direction, seed);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void AttackFeedbackRpc(byte slot, Vector2 origin, Vector2 direction, int seed)
        {
            var weapon = _holder.GetWeapon(slot);
            if (weapon == null) return;
            weapon.PlayFeedback(Context(origin, direction, seed), IsServer);
            Attacked?.Invoke(direction, weapon.Definition);
        }

        private AttackContext Context(Vector2 origin, Vector2 direction, int seed) => new()
        {
            Origin = origin,
            Direction = direction,
            Seed = seed,
            Team = Avatar.Health.Team,
            SourceClientId = OwnerClientId,
            Attacker = gameObject,
        };
    }
}
