// Ported from Funky Station (forky-station PR #405). Inferus did not have Funky's
// FactionIconPrototype status-icon type at the time of porting; defined here so the
// union leadership/steward status icons (status_icons.yml) load unchanged.
using Robust.Shared.Prototypes;

namespace Content.Shared._Funkystation.Unions;

/// <summary>
/// A faction status icon (e.g. union leadership / steward), shown via <see cref="Content.Shared.StatusIcon.Components.GetStatusIconsEvent"/>.
/// </summary>
[Prototype]
public sealed partial class FactionIconPrototype : StatusIcon.StatusIconData, IPrototype
{
    /// <inheritdoc/>
    [IdDataField]
    public string ID { get; private set; } = default!;
}