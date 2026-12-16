using Content.Shared._Floof.Consent.Prototypes;
using Content.Shared._Floof.Consent.Systems;
using Content.Shared._Inferus.Ejaculation;
using Content.Shared.Preferences;
using Robust.Shared.Prototypes;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Station.Systems;

public sealed partial class StationSpawningSystem
{
    private void HandleInferusNSFW(EntityUid entity, HumanoidCharacterProfile profile)
    {
        if (profile.EjaculationEnabled)
            AddComp(entity, new EjaculationComponent()
            {
                EjaculationCapacity = profile.EjaculationCapacity,
                EjaculationProportion = profile.EjaculationProportion,
                EjaculationReagent = profile.EjaculationReagent,
                EjaculationRecovery = profile.EjaculationRecovery
            });
    }
}
