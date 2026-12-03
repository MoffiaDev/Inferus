using System.Numerics;
using Content.Shared._Inferus.Treatment;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Maths;

namespace Content.Client._Inferus.Treatment;

/// <summary>
/// The limb of the ointment minigame, a band or a circle covered by a grid of cells that ointment is painted into.
/// It fills its LayoutContainer and draws the limb inside LimbRect, which is in UI units. Set FillColor, OutlineColor,
/// OutlineThickness and SalveColor in XAML.
/// </summary>
public sealed class OintmentLimbControl : Control
{
    /// <summary>How many cells go across the short side of a band, a circle gets more since it has no long side</summary>
    private const int ShortSideCells = 10;
    private const int RoundCells = 16;

    public Color FillColor { get; set; } = Color.FromHex("#A0503AB0");
    public Color OutlineColor { get; set; } = Color.White;
    public Color SalveColor { get; set; } = Color.FromHex("#F4EFE2F0");

    /// <summary>How thick the limb outline is, in UI units</summary>
    public float OutlineThickness { get; set; } = 3f;

    /// <summary>How big each blob of ointment is drawn, as a fraction of a cell. Over 0.5 the blobs run together</summary>
    public float BlobSize { get; set; } = 0.85f;

    /// <summary>Where the limb is, in UI units inside this control</summary>
    public UIBox2 LimbRect { get; private set; }

    public TreatmentLimbShape Shape { get; private set; } = TreatmentLimbShape.Wide;

    /// <summary>How much of the limb is covered, from 0 to 1</summary>
    public float Coverage { get; private set; }

    /// <summary>Lets a fresh coat fade the old ointment away, 1 is fully shown</summary>
    public float SalveAlpha { get; set; } = 1f;

    private float[] _cells = [];
    private bool[] _inside = [];
    private int _insideCount;
    private int _cols;
    private int _rows;
    private Vector2[] _outline = [];
    private Vector2[] _band = [];
    private Vector2[] _fan = [];
    private Vector2[] _strip = [];
    private readonly Vector2[] _corners = new Vector2[4];

    public OintmentLimbControl()
    {
        MouseFilter = MouseFilterMode.Ignore;
    }

    /// <summary>
    /// Puts the limb at the given place. A new shape wipes the ointment, the same shape keeps it even if it moves or resizes,
    /// since the cells are laid out over the limb and not the screen
    /// </summary>
    public void SetLimb(TreatmentLimbShape shape, UIBox2 rect)
    {
        var reshape = shape != Shape || _cells.Length == 0;
        Shape = shape;
        LimbRect = rect;

        if (reshape)
            BuildGrid();
    }

    /// <summary>Wipes all the ointment off for a fresh coat</summary>
    public void Clear()
    {
        Array.Clear(_cells);
        Coverage = 0f;
    }

    /// <summary>Whether a point, in UI units, is on the limb</summary>
    public bool Contains(Vector2 point)
    {
        if (LimbRect.Width <= 0f || LimbRect.Height <= 0f)
            return false;

        return InShape(Normalize(point));
    }

    /// <summary>
    /// Works ointment into every cell under a round brush. Cells near the middle of the brush get the most.
    /// Amount is how much a cell under the middle gets, 1 covers it.
    /// </summary>
    public void Paint(Vector2 point, float radius, float amount)
    {
        if (amount <= 0f || radius <= 0f || _cells.Length == 0)
            return;

        var size = LimbRect.Size;
        var cellW = size.X / _cols;
        var cellH = size.Y / _rows;
        var local = point - LimbRect.TopLeft;

        var minX = Math.Max(0, (int) MathF.Floor((local.X - radius) / cellW));
        var maxX = Math.Min(_cols - 1, (int) MathF.Floor((local.X + radius) / cellW));
        var minY = Math.Max(0, (int) MathF.Floor((local.Y - radius) / cellH));
        var maxY = Math.Min(_rows - 1, (int) MathF.Floor((local.Y + radius) / cellH));

        var changed = false;
        for (var y = minY; y <= maxY; y++)
        {
            for (var x = minX; x <= maxX; x++)
            {
                var index = y * _cols + x;
                if (!_inside[index] || _cells[index] >= 1f)
                    continue;

                var cell = new Vector2((x + 0.5f) * cellW, (y + 0.5f) * cellH);
                var distance = Vector2.Distance(cell, local);
                if (distance > radius)
                    continue;

                _cells[index] = MathF.Min(1f, _cells[index] + amount * (1f - 0.6f * distance / radius));
                changed = true;
            }
        }

        if (changed)
            UpdateCoverage();
    }

    private void UpdateCoverage()
    {
        if (_insideCount == 0)
        {
            Coverage = 0f;
            return;
        }

        var total = 0f;
        for (var i = 0; i < _cells.Length; i++)
        {
            if (_inside[i])
                total += _cells[i];
        }

        Coverage = Math.Clamp(total / _insideCount, 0f, 1f);
    }

    private void BuildGrid()
    {
        if (Shape == TreatmentLimbShape.Round)
        {
            _cols = RoundCells;
            _rows = RoundCells;
        }
        else
        {
            // Square cells, so the blobs look the same either way round
            var vertical = Shape == TreatmentLimbShape.Vertical;
            var aspect = vertical ? AspectOf(Shape) : 1f / AspectOf(Shape);
            var shortCells = Shape == TreatmentLimbShape.Wide ? ShortSideCells + 4 : ShortSideCells;
            var longCells = Math.Max(shortCells, (int) MathF.Round(shortCells * aspect));
            _cols = vertical ? shortCells : longCells;
            _rows = vertical ? longCells : shortCells;
        }

        _cells = new float[_cols * _rows];
        _inside = new bool[_cols * _rows];
        _insideCount = 0;

        for (var y = 0; y < _rows; y++)
        {
            for (var x = 0; x < _cols; x++)
            {
                // A cell counts if its middle is on the limb, so the edge of a circle is not left impossible to fill
                var inside = InShape(new Vector2((x + 0.5f) / _cols, (y + 0.5f) / _rows));
                _inside[y * _cols + x] = inside;
                if (inside)
                    _insideCount++;
            }
        }

        Coverage = 0f;
    }

    /// <summary>How tall a limb of this shape is for its width, the minigame lays it out with this</summary>
    public static float AspectOf(TreatmentLimbShape shape)
    {
        return shape switch
        {
            TreatmentLimbShape.Horizontal => 0.27f,
            TreatmentLimbShape.Vertical => 1f / 0.27f,
            TreatmentLimbShape.Wide => 0.55f,
            _ => 1f,
        };
    }

    private Vector2 Normalize(Vector2 point)
    {
        return (point - LimbRect.TopLeft) / LimbRect.Size;
    }

    /// <summary>Whether a point given from 0 to 1 across the limb rect is on the limb</summary>
    private bool InShape(Vector2 n)
    {
        if (n.X < 0f || n.X > 1f || n.Y < 0f || n.Y > 1f)
            return false;

        var size = LimbRect.Size;
        if (size.X <= 0f || size.Y <= 0f)
            size = Shape switch
            {
                TreatmentLimbShape.Horizontal or TreatmentLimbShape.Wide => new Vector2(1f, AspectOf(Shape)),
                TreatmentLimbShape.Vertical => new Vector2(1f / AspectOf(Shape), 1f),
                _ => Vector2.One,
            };

        var p = n * size;
        if (Shape == TreatmentLimbShape.Round)
            return Vector2.Distance(p, size / 2f) <= MathF.Min(size.X, size.Y) / 2f;

        // A band is a rounded box, the corners are rounded by a part of its short side
        var corner = MathF.Min(size.X, size.Y) * CornerFraction;
        var cx = Math.Clamp(p.X, corner, size.X - corner);
        var cy = Math.Clamp(p.Y, corner, size.Y - corner);
        return Vector2.Distance(p, new Vector2(cx, cy)) <= corner;
    }

    private float CornerFraction => Shape == TreatmentLimbShape.Wide ? 0.3f : 0.45f;

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        if (LimbRect.Width <= 0f || LimbRect.Height <= 0f)
            return;

        var scale = UIScale;
        var rect = new UIBox2(LimbRect.TopLeft * scale, LimbRect.BottomRight * scale);
        if (rect.Width < 1f || rect.Height < 1f)
            return;

        var thickness = MathF.Max(1f, OutlineThickness * scale);

        BuildOutline(rect, 0f, ref _outline);

        // Fill, a fan from the middle works since the shape is convex
        if (FillColor.A > 0f)
        {
            if (_fan.Length != _outline.Length + 2)
                _fan = new Vector2[_outline.Length + 2];

            var fan = _fan;
            fan[0] = rect.Center;
            for (var i = 0; i < _outline.Length; i++)
            {
                fan[i + 1] = _outline[i];
            }

            fan[^1] = _outline[0];
            handle.DrawPrimitives(DrawPrimitiveTopology.TriangleFan, fan, FillColor);
        }

        // The ointment, one blob per cell, and only on cells that are on the limb
        if (SalveAlpha > 0f && _cells.Length > 0)
        {
            var cellW = rect.Width / _cols;
            var cellH = rect.Height / _rows;
            var blob = MathF.Max(cellW, cellH) * BlobSize;
            for (var y = 0; y < _rows; y++)
            {
                for (var x = 0; x < _cols; x++)
                {
                    var value = _cells[y * _cols + x];
                    if (value <= 0.02f)
                        continue;

                    var center = rect.TopLeft + new Vector2((x + 0.5f) * cellW, (y + 0.5f) * cellH);
                    // A thin smear shows small and see-through, a worked in one is a full blob
                    var eased = value * (2f - value);
                    handle.DrawCircle(center, blob * (0.45f + 0.55f * eased), SalveColor.WithAlpha(SalveColor.A * eased * SalveAlpha));
                }
            }
        }

        if (OutlineColor.A <= 0f)
            return;

        // The outline is a band between the edge and an inset copy of it
        BuildOutline(rect, thickness, ref _band);
        if (_strip.Length != (_outline.Length + 1) * 2)
            _strip = new Vector2[(_outline.Length + 1) * 2];

        var strip = _strip;
        for (var i = 0; i <= _outline.Length; i++)
        {
            var j = i % _outline.Length;
            strip[i * 2] = _band[j];
            strip[i * 2 + 1] = _outline[j];
        }

        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleStrip, strip, OutlineColor);
    }

    /// <summary>The edge of the limb in pixels, pulled in by inset, going round clockwise</summary>
    private void BuildOutline(UIBox2 rect, float inset, ref Vector2[] points)
    {
        const int arcSteps = 12;

        // A small limb, like on the first frame before layout, can be thinner than the outline
        inset = Math.Clamp(inset, 0f, MathF.Min(rect.Width, rect.Height) / 2f);
        var box = new UIBox2(rect.Left + inset, rect.Top + inset, rect.Right - inset, rect.Bottom - inset);
        if (Shape == TreatmentLimbShape.Round)
        {
            const int steps = 64;
            if (points.Length != steps)
                points = new Vector2[steps];

            var radius = MathF.Min(box.Width, box.Height) / 2f;
            for (var i = 0; i < steps; i++)
            {
                var a = MathF.Tau * i / steps;
                points[i] = box.Center + new Vector2(MathF.Cos(a), MathF.Sin(a)) * radius;
            }

            return;
        }

        var corner = MathF.Max(0f, MathF.Min(rect.Width, rect.Height) * CornerFraction - inset);
        if (points.Length != arcSteps * 4)
            points = new Vector2[arcSteps * 4];

        // The middles of the four corner arcs, going round clockwise from the top left
        var centers = _corners;
        centers[0] = new Vector2(box.Right - corner, box.Top + corner);
        centers[1] = new Vector2(box.Right - corner, box.Bottom - corner);
        centers[2] = new Vector2(box.Left + corner, box.Bottom - corner);
        centers[3] = new Vector2(box.Left + corner, box.Top + corner);

        for (var c = 0; c < 4; c++)
        {
            var start = -MathF.PI / 2f + c * MathF.PI / 2f;
            for (var i = 0; i < arcSteps; i++)
            {
                var a = start + MathF.PI / 2f * i / (arcSteps - 1);
                points[c * arcSteps + i] = centers[c] + new Vector2(MathF.Cos(a), MathF.Sin(a)) * corner;
            }
        }
    }
}
