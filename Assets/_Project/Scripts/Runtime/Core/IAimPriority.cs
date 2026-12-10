namespace LastDescent.Core
{
    /// <summary>
    /// Optional on a damageable target: auto-aim picks the highest priority in range before the nearest.
    /// Boss-fight objectives (armor pylons, the Guardian) use this so shots stop locking onto the minions around them.
    /// </summary>
    public interface IAimPriority
    {
        /// <summary>0 = ordinary enemy. Higher is picked first while in range.</summary>
        int AimPriority { get; }
    }
}
