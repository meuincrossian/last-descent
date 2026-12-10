using System;
using LastDescent.Core;
using UnityEngine;

namespace LastDescent.Bot
{
    /// <summary>
    /// The bot's "controller": an <see cref="IPlayerIntent"/> written by <see cref="BotBrain"/> on the server.
    /// Player, combat and trap code read it exactly like a human's <c>PlayerInputReader</c>.
    /// </summary>
    public class BotIntent : MonoBehaviour, IPlayerIntent
    {
        /// <inheritdoc/>
        public Vector2 Move { get; private set; }
        /// <inheritdoc/>
        public Vector2 PointerWorld { get; private set; }
        /// <inheritdoc/>
        public bool FireHeld { get; private set; }

        /// <inheritdoc/>
        public event Action DodgePressed, GrenadePressed, SwapWeaponPressed, InteractPressed,
            UsePotionPressed, GiftGoldPressed, SendSupplyPressed, PrimaryPressed, SecondaryPressed;
        /// <inheritdoc/>
        public event Action<int> SlotSelected, SlotCycled, PingPressed;

        /// <summary>Set the movement (clamped to length 1).</summary>
        public void SetMove(Vector2 move) => Move = Vector2.ClampMagnitude(move, 1f);
        /// <summary>Set the pointer (trap placement target, aim bias).</summary>
        public void SetPointer(Vector2 world) => PointerWorld = world;
        /// <summary>Hold or release Fire.</summary>
        public void SetFire(bool held) => FireHeld = held;

        /// <summary>Release every held input (stop moving and firing).</summary>
        public void ReleaseAll()
        {
            Move = Vector2.zero;
            FireHeld = false;
        }

        /// <summary>Press Dodge.</summary>
        public void PressDodge() => DodgePressed?.Invoke();
        /// <summary>Press Grenade.</summary>
        public void PressGrenade() => GrenadePressed?.Invoke();
        /// <summary>Press Swap weapon.</summary>
        public void PressSwapWeapon() => SwapWeaponPressed?.Invoke();
        /// <summary>Press Interact.</summary>
        public void PressInteract() => InteractPressed?.Invoke();
        /// <summary>Press Use potion.</summary>
        public void PressUsePotion() => UsePotionPressed?.Invoke();
        /// <summary>Press Gift gold.</summary>
        public void PressGiftGold() => GiftGoldPressed?.Invoke();
        /// <summary>Press Send supply.</summary>
        public void PressSendSupply() => SendSupplyPressed?.Invoke();
        /// <summary>Press Primary (place trap).</summary>
        public void PressPrimary() => PrimaryPressed?.Invoke();
        /// <summary>Press Secondary (sell trap).</summary>
        public void PressSecondary() => SecondaryPressed?.Invoke();
        /// <summary>Choose slot 1..6.</summary>
        public void SelectSlot(int slot) => SlotSelected?.Invoke(slot);
        /// <summary>Cycle slots (+1 / -1).</summary>
        public void CycleSlot(int direction) => SlotCycled?.Invoke(direction);
        /// <summary>Quick signal 1..3.</summary>
        public void Ping(int signal) => PingPressed?.Invoke(signal);

        private void Awake() => PointerWorld = transform.position;
        private void OnDisable() => ReleaseAll();
    }
}
