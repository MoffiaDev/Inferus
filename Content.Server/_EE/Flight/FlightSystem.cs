using Content.Shared._EE.Flight;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;

namespace Content.Server._EE.Flight;

/// <summary>
/// DeltaV's shared flight system called <c>SharedStaminaSystem.ToggleStaminaDrain</c>, which does not
/// exist in this codebase. The stamina drain while flying is implemented here on the server instead.
/// </summary>
public sealed partial class FlightSystem : SharedFlightSystem
{
    [Dependency] private SharedStaminaSystem _stamina = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<FlightComponent>();
        while (query.MoveNext(out var uid, out var component))
        {
            if (!component.IsCurrentlyFlying || component.StaminaDrainRate <= 0f)
                continue;

            component.DrainAccumulator += frameTime;
            if (component.DrainAccumulator < 0.5f)
                continue;

            if (TryComp<StaminaComponent>(uid, out var stamina))
                _stamina.TryTakeStamina(uid, component.StaminaDrainRate * component.DrainAccumulator, stamina, visual: true);

            component.DrainAccumulator = 0f;
        }
    }
}
