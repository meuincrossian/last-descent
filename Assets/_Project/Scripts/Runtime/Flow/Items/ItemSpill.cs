using System.Collections.Generic;
using LastDescent.Core;
using LastDescent.Player;
using UnityEngine;

namespace LastDescent.Flow
{
    /// <summary>Server helper: pops items out of a chest or rack onto the floor, fanned out in front of it.</summary>
    public static class ItemSpill
    {
        /// <summary>
        /// Drop each item as an <see cref="ItemPickup"/> that only <paramref name="opener"/> may take.
        /// Without a prefab the items go straight into the opener's inventory. Returns how many came out.
        /// </summary>
        public static int Spill(ItemPickup prefab, IReadOnlyList<ItemDefinition> items, Vector2 origin, GameObject opener)
        {
            if (items == null) return 0;
            var recipient = opener ? opener.GetComponent<IPlayerAvatar>() : null;
            int count = 0;
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (!item) continue;
                if (!prefab) { if (Interactors.Give(opener, item)) count++; continue; }
                // Fan out downward (towards the camera), 0.9 units below the chest.
                float t = items.Count == 1 ? 0.5f : i / (float)(items.Count - 1);
                var dir = Quaternion.Euler(0f, 0f, Mathf.Lerp(-50f, 50f, t)) * Vector2.down;
                if (ItemPickup.ServerDrop(prefab, item, origin + (Vector2)dir * 0.9f, (Vector2)dir * 2.5f, recipient)) count++;
            }
            return count;
        }
    }
}
