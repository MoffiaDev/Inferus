namespace Content.Server._Inferus.Pursuer.Components;

/// <summary>
/// Marks the mob currently being hunted by the Pursuer.
/// Used by the Pursuer's pinpointer (component: PursuerTarget) to track the target.
/// </summary>
[RegisterComponent]
public sealed partial class PursuerTargetComponent : Component;