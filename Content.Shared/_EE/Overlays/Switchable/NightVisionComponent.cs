using Content.Shared.Actions;
using Robust.Shared.GameStates;

namespace Content.Shared._EE.Overlays.Switchable;

// Inferus - renamed the prototype registration to EE-NightVision; upstream already ships
// a Content.Shared.Overlays.NightVisionComponent and the component registry rejects duplicate names.
[RegisterComponent, NetworkedComponent, ComponentProtoName("EE-NightVision")]
public sealed partial class NightVisionComponent : SwitchableOverlayComponent
{
    public override string? ToggleAction { get; set; } = "ToggleNightVision";

    public override Color Color { get; set; } = Color.FromHex("#98FB98");
}

public sealed partial class ToggleNightVisionEvent : InstantActionEvent;
