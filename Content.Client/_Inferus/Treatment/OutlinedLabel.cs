using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Maths;

namespace Content.Client._Inferus.Treatment;

/// <summary>
/// A label with an outline, so it stays readable over anything. The outline is the text drawn again in the outline colour
/// around the real text. Text, FontSize, OutlineColor, OutlineSize and TextColor can be set in XAML.
/// </summary>
public sealed class OutlinedLabel : Control
{
    private const string FontPath = "/Fonts/NotoSans/NotoSans-Regular.ttf";

    private static readonly (int X, int Y)[] Offsets =
    [
        (-1, -1), (0, -1), (1, -1),
        (-1, 0), (1, 0),
        (-1, 1), (0, 1), (1, 1),
    ];

    private readonly List<Label> _outline = new();
    private readonly Label _label = new();
    private string? _text;
    private int _fontSize;
    private float _outlineSize = 1f;
    private Color _outlineColor = Color.Black;

    public OutlinedLabel()
    {
        MouseFilter = MouseFilterMode.Ignore;

        foreach (var _ in Offsets)
        {
            var label = new Label { MouseFilter = MouseFilterMode.Ignore, FontColorOverride = _outlineColor };
            _outline.Add(label);
            AddChild(label);
        }

        _label.MouseFilter = MouseFilterMode.Ignore;
        AddChild(_label);
        ApplyLayout();
    }

    public string? Text
    {
        get => _text;
        set
        {
            _text = value;
            _label.Text = value;
            foreach (var label in _outline)
            {
                label.Text = value;
            }
        }
    }

    /// <summary>The size of the text. Leave it unset to use the normal UI size.</summary>
    public int FontSize
    {
        get => _fontSize;
        set
        {
            _fontSize = value;
            ApplyFont();
        }
    }

    public Color OutlineColor
    {
        get => _outlineColor;
        set
        {
            _outlineColor = value;
            foreach (var label in _outline)
            {
                label.FontColorOverride = value;
            }
        }
    }

    /// <summary>How far the outline reaches, in UI units.</summary>
    public float OutlineSize
    {
        get => _outlineSize;
        set
        {
            _outlineSize = value;
            ApplyLayout();
        }
    }

    public Color TextColor
    {
        set => _label.FontColorOverride = value;
    }

    private void ApplyFont()
    {
        if (_fontSize <= 0)
            return;

        var cache = IoCManager.Resolve<IResourceCache>();
        var font = new VectorFont(cache.GetResource<FontResource>(FontPath), _fontSize);

        _label.FontOverride = font;
        foreach (var label in _outline)
        {
            label.FontOverride = font;
        }
    }

    // Every copy gets the same margins in total, so the control stays the same size and only the text inside it moves.
    private void ApplyLayout()
    {
        var pad = _outlineSize;
        _label.Margin = new Thickness(pad);

        for (var i = 0; i < Offsets.Length; i++)
        {
            var (x, y) = Offsets[i];
            _outline[i].Margin = new Thickness(pad + x * pad, pad + y * pad, pad - x * pad, pad - y * pad);
        }
    }
}