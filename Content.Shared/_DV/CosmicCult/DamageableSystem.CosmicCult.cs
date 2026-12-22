// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Damage;
using Content.Shared.Damage.Components;

namespace Content.Shared.Damage.Systems;

// This partial lives inside DamageableSystem
// itself because the Damage field is [Access(typeof(DamageableSystem), Other = AccessPermissions.None)]
// and the Cosmic Colossus heals half of its accumulated damage when it wakes up.
public sealed partial class DamageableSystem
{
    /// <summary>
    /// Heals exactly half of the damage an entity currently has, evenly across damage types.
    /// </summary>
    public void HealHalfDamage(Entity<DamageableComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return;

        var half = new DamageSpecifier();
        foreach (var (type, value) in ent.Comp.Damage.DamageDict)
            half.DamageDict[type] = -value / 2;

        TryChangeDamage(ent, half, ignoreResistances: true);
    }
}
