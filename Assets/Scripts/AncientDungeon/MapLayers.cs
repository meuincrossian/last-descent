using UnityEngine;

namespace AncientDungeon
{
    /// <summary>
    /// How a map object interacts with characters and projectiles.
    /// Each category lives on its own physics layer (see <see cref="MapLayers"/>).
    /// </summary>
    public enum PropCategory
    {
        /// <summary>Blocks movement AND projectiles: pillars, boulders, statues, shelves, crates, barrels.</summary>
        Cover,
        /// <summary>Blocks movement only; projectiles fly over: rocks, pots, chest, braziers, table.</summary>
        Obstacle,
        /// <summary>No collision, drawn on the floor: grass, bones, cobwebs, coins.</summary>
        Walkable,
        /// <summary>Trigger that hurts whoever stands on it: spike traps.</summary>
        Hazard,
    }

    /// <summary>Physics + sorting layer names shared by the importer and gameplay code.</summary>
    public static class MapLayers
    {
        // Physics layers
        public const string Wall = "Wall";
        public const string Cover = "Cover";
        public const string Obstacle = "Obstacle";
        public const string Hazard = "Hazard";
        public const string Door = "Door";
        public const string Walkable = "Walkable";
        public const string Player = "Player";
        public const string Enemy = "Enemy";
        public const string Projectile = "Projectile";

        public static readonly string[] All = { Wall, Cover, Obstacle, Hazard, Door, Walkable, Player, Enemy, Projectile };

        // Sorting layers (render order: Floor below Objects)
        public const string SortFloor = "Floor";
        public const string SortObjects = "Objects";

        /// <summary>Layers that stop characters walking.</summary>
        public static int MovementBlockers => LayerMask.GetMask(Wall, Cover, Obstacle, Door);

        /// <summary>Layers that stop bullets (use for raycasts / projectile hits).</summary>
        public static int ProjectileBlockers => LayerMask.GetMask(Wall, Cover, Door);

        public static string LayerFor(PropCategory c) => c switch
        {
            PropCategory.Cover => Cover,
            PropCategory.Obstacle => Obstacle,
            PropCategory.Hazard => Hazard,
            _ => Walkable,
        };
    }
}
