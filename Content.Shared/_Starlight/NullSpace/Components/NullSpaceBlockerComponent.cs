namespace Content.Shared._Starlight.NullSpace;

/// <summary>
/// Blocks the ability to "phase".
/// </summary>
[RegisterComponent]
public sealed partial class NullSpaceBlockerComponent : Component
{
    /// <summary>
    /// Forces any ent that touches it to unphase.
    /// </summary>
    [DataField]
    public bool UnphaseOnCollide = true;
}
