using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Maths;

namespace Content.Client._Inferus.Treatment;

/// <summary>
/// The hand every treatment minigame shares, it's a square for now until someone makes arm sprites. (just a week away)
/// Put one in a minigame's XAML as the last child of its layout container, the base control moves it.
/// </summary>
public sealed class MinigameHand : PanelContainer
{
    private readonly StyleBoxFlat _box = new();

    public Color IdleColor { get; set; } = Color.White;
    public Color PainColor { get; set; } = Color.FromHex("#ff0c0c");
    public Color PressedColor { get; set; } = Color.FromHex("#a7ffa7");

    public MinigameHand()
    {
        MinSize = new Vector2(18f, 18f);
        MouseFilter = MouseFilterMode.Ignore;
        PanelOverride = _box;
    }

    /// <summary> Pressed is green, otherwise, the color goes from the idle color toward the pain color as pain goes from 0 to 1. </summary>
    public void Refresh(bool pressing, float pain)
    {
        _box.BackgroundColor = pressing ? PressedColor : Color.InterpolateBetween(IdleColor, PainColor, pain);
    }
}
