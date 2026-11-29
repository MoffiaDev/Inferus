using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Maths;

namespace Content.Client._Inferus.Treatment;

/// <summary>
/// Part of the outline of a circle that fills the size of the control, it starts at StartAngle and goes Sweep radians clockwise on screen
/// </summary>
public sealed class ArcControl : Control
{
    public Color ArcColor { get; set; } = Color.White;
    public float StartAngle { get; set; }
    public float Sweep { get; set; }

    public ArcControl()
    {
        MouseFilter = MouseFilterMode.Ignore;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        if (Sweep <= 0f)
            return;

        var center = new Vector2(PixelWidth, PixelHeight) / 2f;
        var radius = MathF.Min(PixelWidth, PixelHeight) / 2f - 0.5f;
        if (radius <= 0f)
            return;

        var segments = Math.Max(1, (int) MathF.Ceiling(Sweep / MathF.Tau * 72f));
        for (var i = 0; i < segments; i++)
        {
            var a0 = StartAngle + Sweep * i / segments;
            var a1 = StartAngle + Sweep * (i + 1) / segments;
            var from = center + new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * radius;
            var to = center + new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * radius;
            handle.DrawLine(from, to, ArcColor);
        }
    }
}
