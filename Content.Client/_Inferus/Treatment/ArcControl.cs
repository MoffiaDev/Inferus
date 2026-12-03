using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Maths;

namespace Content.Client._Inferus.Treatment;

/// <summary>
/// Part of the outline of a circle that fills the size of the control, it starts at StartAngle and goes Sweep radians clockwise on screen.
/// The band is Thickness pixels wide and grows inwards from the edge of the control.
/// </summary>
public sealed class ArcControl : Control
{
    public Color ArcColor { get; set; } = Color.White;
    public float StartAngle { get; set; }
    public float Sweep { get; set; }

    /// <summary>How wide the arc is in pixels</summary>
    public float Thickness { get; set; } = 1f;

    // Reused between frames so drawing the band does not allocate
    private Vector2[] _verts = [];

    public ArcControl()
    {
        MouseFilter = MouseFilterMode.Ignore;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        if (Sweep <= 0f || ArcColor.A <= 0f)
            return;

        var center = new Vector2(PixelWidth, PixelHeight) / 2f;
        var radius = MathF.Min(PixelWidth, PixelHeight) / 2f - 0.5f;
        if (radius <= 0f)
            return;

        var sweep = MathF.Min(Sweep, MathF.Tau);
        var segments = Math.Max(1, (int) MathF.Ceiling(sweep / MathF.Tau * 96f));

        if (Thickness <= 1f)
        {
            for (var i = 0; i < segments; i++)
            {
                var a0 = StartAngle + sweep * i / segments;
                var a1 = StartAngle + sweep * (i + 1) / segments;
                var from = center + new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * radius;
                var to = center + new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * radius;
                handle.DrawLine(from, to, ArcColor);
            }

            return;
        }

        var inner = MathF.Max(0f, radius - Thickness);
        if (_verts.Length != (segments + 1) * 2)
            _verts = new Vector2[(segments + 1) * 2];

        for (var i = 0; i <= segments; i++)
        {
            var a = StartAngle + sweep * i / segments;
            var dir = new Vector2(MathF.Cos(a), MathF.Sin(a));
            _verts[i * 2] = center + dir * inner;
            _verts[i * 2 + 1] = center + dir * radius;
        }

        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleStrip, _verts, ArcColor);
    }
}
