// SPDX-License-Identifier: MIT

using Content.Server._DV.CosmicCult.Components;
using Content.Server.Atmos.Components;

namespace Content.Server._DV.CosmicCult.EntitySystems;

/// <summary>
/// Entities with a <see cref="PressureImmunityComponent"/> take no barotrauma damage.
/// </summary>
public sealed class CosmicPressureImmunitySystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PressureImmunityComponent, ComponentInit>(OnPressureImmuneInit);
        SubscribeLocalEvent<PressureImmunityComponent, ComponentRemove>(OnPressureImmuneRemove);
    }

    private void OnPressureImmuneInit(EntityUid uid, PressureImmunityComponent pressureImmunity, ComponentInit args)
    {
        if (TryComp<BarotraumaComponent>(uid, out var barotrauma))
        {
            barotrauma.HasImmunity = true;
        }
    }

    private void OnPressureImmuneRemove(EntityUid uid, PressureImmunityComponent pressureImmunity, ComponentRemove args)
    {
        if (TryComp<BarotraumaComponent>(uid, out var barotrauma))
        {
            barotrauma.HasImmunity = false;
        }
    }
}
