namespace NullSpace.Puzzles
{
    /// <summary>
    /// Read-only probe of what a water presenter is showing (tests and the art line's own checks); every
    /// <see cref="IWaterPresenter"/> in the game implements it so the gameplay tests run against whichever look a level uses.
    /// </summary>
    public interface IWaterLooks
    {
        /// <summary>The surface is drawn as a readable mirror (only while the rules say the pool is calm).</summary>
        bool MirrorOn(string poolId);
        /// <summary>The surface is drawn moving (inlet running or level changing).</summary>
        bool RipplesOn(string poolId);
        /// <summary>Height of the drawn surface above the pool bottom (−1 = dry).</summary>
        float SurfaceHeight(string poolId);
    }
}
