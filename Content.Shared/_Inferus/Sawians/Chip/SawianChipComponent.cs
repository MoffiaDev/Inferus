using Content.Shared.Actions;
using Robust.Shared.GameStates;

namespace Content.Shared._Inferus.Sawians.Chip;

/// <summary>
/// Marks the implant entity of a sawian control chip. The implanted body gets <see cref="ChippedComponent"/>.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class SawianChipComponent : Component;

/// <summary>
/// Raised on the chip implant when its owner uses the chip to scan their own health.
/// </summary>
public sealed partial class SawianChipScanActionEvent : InstantActionEvent;
