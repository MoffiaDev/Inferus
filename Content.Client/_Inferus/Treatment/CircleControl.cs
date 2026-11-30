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

    /// <summary>How thick the outline band is in pixels</summary>
    public float OutlineThickness { get; set; } = 1f;

    // Reused between frames so drawing the band does not allocate
    private Vector2[] _verts = [];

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

        var hasOutline = OutlineColor.A > 0f;
        var thickness = hasOutline ? MathF.Min(MathF.Max(OutlineThickness, 1f), radius) : 0f;

        if (FillColor.A > 0f)
            handle.DrawCircle(center, radius - thickness, FillColor);

        if (!hasOutline)
            return;

        // One triangle strip for the whole band, so there are no seams or overlapping lines
        var segments = Math.Max(48, (int) (radius * 0.8f));
        var inner = radius - thickness;
        if (_verts.Length != (segments + 1) * 2)
            _verts = new Vector2[(segments + 1) * 2];

        var verts = _verts;
        for (var i = 0; i <= segments; i++)
        {
            var a = MathF.Tau * i / segments;
            var dir = new Vector2(MathF.Cos(a), MathF.Sin(a));
            verts[i * 2] = center + dir * inner;
            verts[i * 2 + 1] = center + dir * radius;
        }

        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleStrip, verts, OutlineColor);
    }
}
