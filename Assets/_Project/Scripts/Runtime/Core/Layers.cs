using UnityEngine;

namespace LastDescent.Core
{
    /// <summary>
    /// Physics and sorting layer names. The first nine match the art pack's
    /// <c>AncientDungeon.MapLayers</c>; the rest are ours. <c>ProjectSetup</c> creates them
    /// and sets the collision matrix.
    /// </summary>
    public static class Layers
    {
        // Physics layers (art pack)
        public const string Wall = "Wall";
        public const string Cover = "Cover";
        public const string Obstacle = "Obstacle";
        public const string Hazard = "Hazard";
        public const string Door = "Door";
        public const string Walkable = "Walkable";
        public const string Player = "Player";
        public const string Enemy = "Enemy";
        public const string Projectile = "Projectile";
        // Physics layers (ours)
        public const string PlayerProjectile = "PlayerProjectile";
        public const string EnemyProjectile = "EnemyProjectile";
        public const string Trap = "Trap";
        public const string Pickup = "Pickup";
        public const string RoomTrigger = "RoomTrigger";

        // Sorting layers, bottom to top
        public const string SortFloor = "Floor";
        public const string SortObjects = "Objects";
        public const string SortFX = "FX";
        public const string SortOverhead = "Overhead";

        /// <summary>Layers that stop walking.</summary>
        public static int MovementBlockers => LayerMask.GetMask(Wall, Cover, Obstacle, Door);
        /// <summary>Layers that stop bullets and line of sight.</summary>
        public static int ProjectileBlockers => LayerMask.GetMask(Wall, Cover, Door);
        /// <summary>Enemy bodies.</summary>
        public static int Enemies => LayerMask.GetMask(Enemy);
        /// <summary>Player bodies.</summary>
        public static int Players => LayerMask.GetMask(Player);

        /// <summary>Layer index by name (-1 if missing).</summary>
        public static int Index(string name) => LayerMask.NameToLayer(name);
    }
}
