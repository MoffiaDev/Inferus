// SPDX-License-Identifier: AGPL-3.0-or-later

namespace Content.Shared._Goobstation.Religion;

/// <summary>
/// Marks an entity as weak to holy damage.
/// </summary>
[RegisterComponent]
public sealed partial class WeakToHolyComponent : Component
{
    public override bool SessionSpecific => true;

    /// <summary>
    /// Should this entity take holy damage no matter what?
    /// </summary>
    [DataField]
    public bool AlwaysTakeHoly;
}
