namespace NullSpace.Spatial
{
    /// <summary>
    /// Ch5 §1 room scale levels. The JSON names (<c>"Half" | "One" | "Double"</c>) are the enum names; the numeric
    /// values are only an order (smallest first) and are never written to files.
    /// </summary>
    public enum ScaleLevel
    {
        /// <summary>×½.</summary>
        Half,
        /// <summary>×1, the authored size.</summary>
        One,
        /// <summary>×2.</summary>
        Double
    }
}
