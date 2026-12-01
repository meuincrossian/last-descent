using LastDescent.Core;
using UnityEngine;

namespace LastDescent.Flow
{
    /// <summary>Small helpers to read the player behind an interactor GameObject.</summary>
    public static class Interactors
    {
        /// <summary>The player avatar of <paramref name="interactor"/> (or its parents), or null.</summary>
        public static IPlayerAvatar Avatar(GameObject interactor) =>
            interactor ? interactor.GetComponentInParent<IPlayerAvatar>() : null;

        /// <summary>The item receiver of <paramref name="interactor"/> (or its parents), or null.</summary>
        public static IItemReceiver Receiver(GameObject interactor) =>
            interactor ? interactor.GetComponentInParent<IItemReceiver>() : null;

        /// <summary>Role of <paramref name="interactor"/> (None if not a player).</summary>
        public static PlayerRole Role(GameObject interactor) => Avatar(interactor)?.Role ?? PlayerRole.None;

        /// <summary>Give <paramref name="item"/>; false if the receiver is missing or refuses.</summary>
        public static bool Give(GameObject interactor, ItemDefinition item)
        {
            var receiver = Receiver(interactor);
            return item && receiver != null && receiver.TryReceive(item);
        }
    }
}
