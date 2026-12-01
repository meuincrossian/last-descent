using LastDescent.Core;
using UnityEngine;

namespace LastDescent.Player
{
    /// <summary>
    /// The player's <see cref="IItemReceiver"/> (chests, trader, pickups call it on the server).
    /// Routes weapons to <see cref="WeaponHolder"/>, potions to <see cref="PotionSlot"/>, grenades to
    /// <see cref="GrenadeThrower"/>; any other item type is offered to the other <see cref="IItemReceiver"/>
    /// components on the same object (e.g. the Traps feature's trap inventory).
    /// </summary>
    [RequireComponent(typeof(PlayerAvatar))]
    public class PlayerItemReceiver : MonoBehaviour, IItemReceiver
    {
        private WeaponHolder _weapons;
        private PotionSlot _potion;
        private GrenadeThrower _grenades;

        private void Awake()
        {
            _weapons = GetComponent<WeaponHolder>();
            _potion = GetComponent<PotionSlot>();
            _grenades = GetComponent<GrenadeThrower>();
        }

        /// <inheritdoc/>
        public bool TryReceive(ItemDefinition item)
        {
            switch (item)
            {
                case null: return false;
                case WeaponDefinition w: return _weapons && _weapons.ServerReceive(w);
                case PotionDefinition p: return _potion && _potion.ServerTryAdd(p);
                case GrenadeDefinition g: return _grenades && _grenades.ServerAdd(g.ChargesPerItem, g);
            }
            foreach (var other in GetComponents<IItemReceiver>())
                if (!ReferenceEquals(other, this) && other.TryReceive(item)) return true;
            return false;
        }
    }
}
