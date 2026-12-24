using Content.Shared.Actions;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.NullSpace;

/// <summary>
/// Grants the NullPhase action and toggles nullspace for its entity.
/// </summary>
[RegisterComponent]
public sealed partial class NullPhaseComponent : Component
{
    [DataField]
    public EntityUid? PhaseAction;

    /// <summary>
    /// The phase action granted to the entity.
    /// </summary>
    [DataField]
    public EntProtoId PhaseActionPrototype = "NullPhaseAction";

    /// <summary>
    /// Stops the shadekin light flicker while this is worn (clothing use).
    /// </summary>
    [DataField]
    public bool PreventLightFlicker;

    public bool OriginalFlickerFlagState;
}

/// <summary>
/// Raised on the user when the phase action is used.
/// </summary>
public sealed partial class NullPhaseActionEvent : InstantActionEvent { }
