// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.UserInterface;

namespace Content.Shared.UserInterface;

// This partial lives inside ActivatableUISystem
// because ActivatableUIComponent.Key writes are restricted to this class ([Access(typeof(ActivatableUISystem))])
// and the cosmic finale monument enables its UI at runtime.
public sealed partial class ActivatableUISystem
{
    /// <summary>
    /// Sets the <see cref="ActivatableUIComponent.Key"/> of an entity's activatable UI at runtime.
    /// </summary>
    public void SetKey(Entity<ActivatableUIComponent?> ent, Enum key)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return;

        ent.Comp.Key = key;
        Dirty(ent);
    }
}
