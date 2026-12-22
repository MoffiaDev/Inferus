using Content.Client.IconSmoothing.Smoothings;

namespace Content.Client._DV.CosmicCult.IconSmoothing;

/// <summary>
/// Inferus - port of the Cosmic Cult tileset from OmuStation. The malign sprite states
/// (cult0-7, coswindow0-7, state_0-7, decay0-7, void0-7, ...) were authored for the
/// Bay12-derived corner winding used by Omu and DeltaV: counter-clockwise cardinal = 1,
/// diagonal = 2, clockwise cardinal = 4. Inferus' <see cref="CornerSpriteSmoothing"/>
/// mirrors that mapping (clockwise cardinal = 1, diagonal = 2, counter-clockwise = 4),
/// so the two cardinal bits are swapped here to make the states render as they did in Omu.
/// </summary>
public sealed partial class CosmicCornerSpriteSmoothing : CornerSpriteSmoothing
{
    protected override byte GetAppendix(byte directions, byte offset)
    {
        var appendix = base.GetAppendix(directions, offset);

        // Swap bit 0 and bit 2, leave the diagonal bit (bit 1) alone.
        return (byte)(((appendix >> 2) & 0b001) |
                      (appendix & 0b010) |
                      ((appendix & 0b001) << 2));
    }
}