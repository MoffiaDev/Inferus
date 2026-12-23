using Content.Client.IconSmoothing.Smoothings;

namespace Content.Client._Inferus.IconSmoothing;

/// <summary>
/// Corner smoothing for sprite sets made with Bay-12 rotation in mind
/// </summary>
public sealed partial class LegacyCornerSpriteSmoothing : CornerSpriteSmoothing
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
