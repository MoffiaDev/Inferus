using Content.Shared.Roles.Components; // Inferus - ported from DeltaV PR #4459 (Asakim); BaseMindRoleComponent lives in Content.Shared.Roles.Components

namespace Content.Shared._DV.Roles;

/// <summary>
/// Inferus - ported from DeltaV PR #4459 (Asakim mid-round antagonist, originally Monolith PR #2129).
/// Marker mind-role component; RoleRequirement checks for this on the mind.
/// </summary>
[RegisterComponent]
public sealed partial class AsakimRoleComponent : BaseMindRoleComponent;
