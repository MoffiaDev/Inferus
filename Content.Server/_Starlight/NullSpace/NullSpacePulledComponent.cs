namespace Content.Server._Starlight.NullSpace;

/// <summary>
/// Marks an entity pulled along by someone in nullspace so it isn't dropped or shunted when the puller phases.
/// </summary>
[RegisterComponent]
public sealed partial class NullSpacePulledComponent : Component { }
