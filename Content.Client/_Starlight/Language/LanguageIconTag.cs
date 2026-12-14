using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Content.Shared.StatusIcon;
using Robust.Client.GameObjects;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.RichText;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client._Starlight.Language;

/// <summary>
/// Renders a language's JobIconPrototype inline in chat and speech bubbles.
/// </summary>
public sealed partial class LanguageIconTag : IMarkupTagHandler
{
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private IEntitySystemManager _entitySystemManager = default!;

    public string Name => "languageicon";

    public bool TryCreateControl(MarkupNode node, [NotNullWhen(true)] out Control? control)
    {
        control = null;

        var iconId = node.Value.StringValue;
        if (string.IsNullOrWhiteSpace(iconId) || !_prototypeManager.TryIndex<JobIconPrototype>(iconId, out var icon))
            return false;

        var spriteSystem = _entitySystemManager.GetEntitySystem<SpriteSystem>();
        control = new TextureRect
        {
            Texture = spriteSystem.Frame0(icon.Icon),
            Stretch = TextureRect.StretchMode.KeepAspectCentered,
            SetSize = new Vector2(20, 20),
            Margin = new Thickness(1, 0, 3, 0),
            MouseFilter = Control.MouseFilterMode.Stop,
            ToolTip = node.Attributes.TryGetValue("tooltip", out var tooltip)
                ? tooltip.StringValue
                : icon.LocalizedJobName
        };

        return true;
    }
}
