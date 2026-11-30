using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Maths;

namespace Content.Client._Inferus.Treatment;

/// <summary>
/// Small arrows spaced evenly around a circle that fills the size of the control, all pointing clockwise on screen.
/// Phase turns the whole ring, in radians, so a minigame can make the arrows drift the way to go.
/// </summary>
public sealed class ChevronRingControl : Control
{
    public Color ChevronColor { get; set; } = Color.White;

    /// <summary>How many arrows there are around the circle</summary>
    public int Count { get; set; } = 8;

    /// <summary>How long each arrow is in pixels</summary>
    public float ChevronSize { get; set; } = 10f;

    public float Phase { get; set; }

    private Vector2[] _verts = [];

    public ChevronRingControl()
    {
        MouseFilter = MouseFilterMode.Ignore;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        if (Count <= 0 || ChevronColor.A <= 0f || ChevronSize <= 0f)
            return;

        var center = new Vector2(PixelWidth, PixelHeight) / 2f;
        var radius = MathF.Min(PixelWidth, PixelHeight) / 2f;
        if (radius <= 0f)
            return;

        // Two triangles per arrow, a notched arrowhead
        if (_verts.Length != Count * 6)
            _verts = new Vector2[Count * 6];

        var size = ChevronSize * UIScale;
        for (var i = 0; i < Count; i++)
        {
            var a = Phase + MathF.Tau * i / Count;
            var radial = new Vector2(MathF.Cos(a), MathF.Sin(a));
            // With y pointing down, a growing angle goes clockwise on screen
            var forward = new Vector2(-radial.Y, radial.X);
            var p = center + radial * radius;

            var tip = p + forward * size * 0.5f;
            var notch = p - forward * size * 0.1f;
            var left = p - forward * size * 0.5f + radial * size * 0.45f;
            var right = p - forward * size * 0.5f - radial * size * 0.45f;

            _verts[i * 6] = tip;
            _verts[i * 6 + 1] = left;
            _verts[i * 6 + 2] = notch;
            _verts[i * 6 + 3] = tip;
            _verts[i * 6 + 4] = notch;
            _verts[i * 6 + 5] = right;
        }

        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleList, _verts, ChevronColor);
    }
}
