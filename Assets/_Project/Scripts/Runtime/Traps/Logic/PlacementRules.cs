using System;
using System.Collections.Generic;
using LastDescent.Core;

namespace LastDescent.Traps
{
    /// <summary>Outcome of a build, sell, upgrade or supply request.</summary>
    public enum BuildResult : byte
    {
        Ok = 0,
        NotDefender,
        NoTrapSelected,
        OutsideBuildZone,
        Occupied,
        Blocked,
        NotEnoughScrap,
        NoTrapHere,
        MaxLevel,
        OnCooldown,
        NoAttacker,
        NotEnoughEnergy,
        /// <summary>The cell is not one of the 3 cells in front of the Defender.</summary>
        NotInReach,
    }

    /// <summary>
    /// Pure placement validation. World queries are passed in as delegates so the rules are
    /// testable without physics or a scene. Checks run in order: role, selection, zone,
    /// occupancy, blockers, scrap.
    /// </summary>
    public static class PlacementRules
    {
        /// <summary>Validate placing a trap that covers <paramref name="cells"/>.</summary>
        /// <param name="role">Role of the player asking.</param>
        /// <param name="hasDefinition">False when the selected slot is empty.</param>
        /// <param name="scrap">Scrap the player owns.</param>
        /// <param name="cost">Scrap the trap costs.</param>
        /// <param name="cells">Cells the trap would cover.</param>
        /// <param name="inBuildZone">True if a cell lies inside an active build zone.</param>
        /// <param name="isOccupied">True if a trap already covers a cell.</param>
        /// <param name="isBlocked">True if a wall, cover or obstacle covers a cell.</param>
        public static BuildResult Validate(PlayerRole role, bool hasDefinition, int scrap, int cost,
            IReadOnlyList<UnityEngine.Vector2Int> cells,
            Func<UnityEngine.Vector2Int, bool> inBuildZone,
            Func<UnityEngine.Vector2Int, bool> isOccupied,
            Func<UnityEngine.Vector2Int, bool> isBlocked)
        {
            if (role != PlayerRole.Defender) return BuildResult.NotDefender;
            if (!hasDefinition || cells == null || cells.Count == 0) return BuildResult.NoTrapSelected;
            foreach (var c in cells) if (inBuildZone != null && !inBuildZone(c)) return BuildResult.OutsideBuildZone;
            foreach (var c in cells) if (isOccupied != null && isOccupied(c)) return BuildResult.Occupied;
            foreach (var c in cells) if (isBlocked != null && isBlocked(c)) return BuildResult.Blocked;
            if (scrap < cost) return BuildResult.NotEnoughScrap;
            return BuildResult.Ok;
        }

        /// <summary>Validate upgrading a trap at <paramref name="level"/> of <paramref name="maxLevel"/>.</summary>
        public static BuildResult ValidateUpgrade(PlayerRole role, bool trapExists, int level, int maxLevel, int scrap, int cost)
        {
            if (role != PlayerRole.Defender) return BuildResult.NotDefender;
            if (!trapExists) return BuildResult.NoTrapHere;
            if (level >= maxLevel) return BuildResult.MaxLevel;
            if (scrap < cost) return BuildResult.NotEnoughScrap;
            return BuildResult.Ok;
        }
    }
}
