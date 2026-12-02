namespace Content.Shared._Inferus.IdentityManagement;

/// <summary>
/// Raised on a viewer when <see cref="Content.Shared.IdentityManagement.Identity.Name"/> is asked what they see someone as
/// Set <see cref="Name"/> to hide who the target really is from that viewer alone
/// </summary>
/// <param name="Target">The entity being looked at.</param>
/// <param name="Name">The name the viewer sees instead, or null to leave the identity alone.</param>
[ByRefEvent]
public record struct ObscureIdentityEvent(EntityUid Target, string? Name = null);
