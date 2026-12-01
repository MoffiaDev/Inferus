using Robust.Shared.Maths;

namespace Content.Shared._Triad.Atmos;

/// <summary>
/// The blackbody appearance of each radiator thermal bucket.
/// </summary>
/// <remarks>
/// Shared because both sides need it and they must not disagree. The server
/// writes these as the resting values of the networked <c>PointLight</c>, which
/// is what makes a hot radiator keep glowing; the client reads the same table
/// to interpolate between buckets during a transition.
/// </remarks>
public static class RadiatorGlowRamp
{
    /// <summary>
    /// The hue a radiator fades out through, so dimming stays on colour instead
    /// of sliding toward black.
    /// </summary>
    public static readonly Color EmberHue = new(1.7f, 0.30f, 0.09f, 1f);

    /// <summary>
    /// Sprite tint, light energy and light radius for a bucket.
    /// </summary>
    /// <remarks>
    /// Tints are deliberately over-driven past 1.0: the glow layer multiplies
    /// its tint against the mid-grey fin texture (about 0.33), so divide by
    /// about 3 to read these as the intended on-screen colour. Light energy and
    /// radius climb far more gently so a white-hot run does not wash out a
    /// whole compartment. Tune the top of this range, not the bottom.
    /// </remarks>
    public static (Color Tint, float Energy, float Radius) Get(RadiatorThermalBucket bucket)
    {
        return bucket switch
        {
            RadiatorThermalBucket.DullRed => (new Color(1.7f, 0.30f, 0.09f, 1f), 0.6f, 2.0f),
            RadiatorThermalBucket.CherryRed => (new Color(2.6f, 0.55f, 0.15f, 1f), 0.8f, 2.3f),
            RadiatorThermalBucket.Orange => (new Color(3.0f, 1.40f, 0.30f, 1f), 1.0f, 2.6f),
            RadiatorThermalBucket.Yellow => (new Color(3.1f, 2.40f, 0.75f, 1f), 1.25f, 2.9f),
            RadiatorThermalBucket.White => (new Color(3.2f, 2.90f, 2.60f, 1f), 1.5f, 3.2f),
            _ => (EmberHue.WithAlpha(0f), 0f, 2.0f),
        };
    }

    /// <summary>
    /// Whether a bucket emits at all.
    /// </summary>
    public static bool IsLit(RadiatorThermalBucket bucket) => bucket >= RadiatorThermalBucket.DullRed;

    /// <summary>
    /// Scale an over-driven sprite tint back into 0-1 without shifting its hue,
    /// for use as a light colour.
    /// </summary>
    public static Color ToLightColor(Color tint)
    {
        var peak = MathF.Max(tint.R, MathF.Max(tint.G, tint.B));
        if (peak <= 1f)
            return tint.WithAlpha(1f);

        return new Color(tint.R / peak, tint.G / peak, tint.B / peak, 1f);
    }
}
