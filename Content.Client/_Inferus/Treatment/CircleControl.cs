using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Maths;

namespace Content.Client._Inferus.Treatment;

/// <summary>
/// A circle that fills the size of the control
/// </summary>
public sealed class CircleControl : Control
{
    public Color FillColor { get; set; } = Color.Transparent;
    public Color OutlineColor { get; set; } = Color.Transparent;

    public CircleControl()
    {
        MouseFilter = MouseFilterMode.Ignore;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var center = new Vector2(PixelWidth, PixelHeight) / 2f;
        var radius = MathF.Min(PixelWidth, PixelHeight) / 2f - 0.5f;
        if (radius <= 0f)
            return;

        if (FillColor.A > 0f)
            handle.DrawCircle(center, radius, FillColor);

        if (OutlineColor.A > 0f)
            handle.DrawCircle(center, radius, OutlineColor, false);
    }
}
