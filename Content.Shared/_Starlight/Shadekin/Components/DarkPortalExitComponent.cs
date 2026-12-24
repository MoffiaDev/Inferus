namespace Content.Shared._Starlight.Shadekin.Components;

/// <summary>
/// Marks a mapper-placed arrival point for dark hub portals. A dark hub without a linked portal
/// network warps its subject to one of these instead of a random safe warp point (see <see cref="DarkHubSystem"/>).
/// </summary>
[RegisterComponent]
public sealed partial class DarkPortalExitComponent : Component
{
}