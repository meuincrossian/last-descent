namespace LastDescent.FX
{
    /// <summary>
    /// Optional on a damageable: names the pixelfx effect <see cref="HitFeedback"/> plays when it dies
    /// (e.g. an enemy's <c>EnemyDefinition.DeathFx</c>). Empty = the default effect.
    /// </summary>
    public interface IDeathFxSource
    {
        /// <summary>pixelfx id (see <see cref="PixelFxId"/>), or empty.</summary>
        string DeathFxId { get; }
    }
}
