using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Shadekin.Components;

/// <summary>
/// Marks a dark hub portal. When it has no linked portal network, entering it warps the subject
/// to a random safe warp point instead (see <see cref="DarkHubSystem"/>).
/// </summary>
[RegisterComponent]
public sealed partial class DarkHubComponent : Component
{
    /// <summary>
    /// Shadow effect spawned where the subject arrives.
    /// </summary>
    [DataField]
    public EntProtoId ShadekinShadow = "ShadekinShadow";
}
