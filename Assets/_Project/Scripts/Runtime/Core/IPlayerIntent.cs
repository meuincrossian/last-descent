using System;
using UnityEngine;

namespace LastDescent.Core
{
    /// <summary>
    /// What a player wants to do this frame. Implemented by <see cref="PlayerInputReader"/>
    /// (human, owner machine only) and by the bot brain (server). Player, combat and trap
    /// code read only this interface, so a bot and a human drive the same code.
    /// </summary>
    public interface IPlayerIntent
    {
        /// <summary>Movement, length 0..1.</summary>
        Vector2 Move { get; }
        /// <summary>Where the pointer is in world space (trap placement, aim bias).</summary>
        Vector2 PointerWorld { get; }
        /// <summary>Fire / attack is held.</summary>
        bool FireHeld { get; }

        /// <summary>Dodge roll pressed.</summary>
        event Action DodgePressed;
        /// <summary>Grenade pressed.</summary>
        event Action GrenadePressed;
        /// <summary>Swap weapon pressed.</summary>
        event Action SwapWeaponPressed;
        /// <summary>Interact (E) pressed. Also "upgrade trap" for the Defender.</summary>
        event Action InteractPressed;
        /// <summary>Drink potion pressed.</summary>
        event Action UsePotionPressed;
        /// <summary>Gift 20 gold pressed.</summary>
        event Action GiftGoldPressed;
        /// <summary>Send supply (Defender → Attacker) pressed.</summary>
        event Action SendSupplyPressed;
        /// <summary>Primary click (place trap) pressed.</summary>
        event Action PrimaryPressed;
        /// <summary>Secondary click (sell trap) pressed.</summary>
        event Action SecondaryPressed;
        /// <summary>Slot 1..6 chosen (trap or item slot).</summary>
        event Action<int> SlotSelected;
        /// <summary>Scroll to the next (+1) or previous (-1) slot.</summary>
        event Action<int> SlotCycled;
        /// <summary>Quick signal 1..3 (Z X C).</summary>
        event Action<int> PingPressed;
    }
}
