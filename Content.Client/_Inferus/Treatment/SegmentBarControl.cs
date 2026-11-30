using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Maths;

namespace Content.Client._Inferus.Treatment;

/// <summary>
/// A progress bar split into equal segments, each segment is one use of the treatment. Value goes from 0 to 1 across the
/// whole bar. Set the colours and Segments in XAML.
/// </summary>
public sealed class SegmentBarControl : Control
{
    public Color BackgroundColor { get; set; } = Color.FromHex("#00000099");
    public Color FillColor { get; set; } = Color.FromHex("#F4EFE2");
    public Color DoneColor { get; set; } = Color.FromHex("#7CFC7C");
    public Color DividerColor { get; set; } = Color.FromHex("#FFFFFFAA");

    public int Segments { get; set; } = 2;

    /// <summary>The gap between segments, in UI units</summary>
    public float Gap { get; set; } = 3f;

    public float Value { get; set; }

    public SegmentBarControl()
    {
        MouseFilter = MouseFilterMode.Ignore;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var segments = Math.Max(1, Segments);
        var gap = Gap * UIScale;
        var width = (PixelWidth - gap * (segments - 1)) / segments;
        if (width <= 0f)
            return;

        var value = Math.Clamp(Value, 0f, 1f) * segments;
        for (var i = 0; i < segments; i++)
        {
            var left = i * (width + gap);
            var box = new UIBox2(left, 0f, left + width, PixelHeight);
            handle.DrawRect(box, BackgroundColor);

            // A full segment turns green, so it is clear an ointment has been used
            var fill = Math.Clamp(value - i, 0f, 1f);
            if (fill > 0f)
                handle.DrawRect(new UIBox2(left, 0f, left + width * fill, PixelHeight), fill >= 1f ? DoneColor : FillColor);

            handle.DrawRect(box, DividerColor, false);
        }
    }
}
