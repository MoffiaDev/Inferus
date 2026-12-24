using Content.Shared._Starlight.Shadekin.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.Shadekin;

/// <summary>
/// Spawns a dark hub portal at every mapper-placed <see cref="DarkPortalExitComponent"/> when its map
/// initializes, so anomalies have a portal to return to "The Dark" through. The marker itself is kept:
/// it stays as the arrival point the hub on "The Dark" warps to.
/// </summary>
public sealed partial class DarkPortalMapInitSystem : EntitySystem
{
    private static readonly EntProtoId ReturnPortal = "PortalShadekinReturn";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<DarkPortalExitComponent, MapInitEvent>(OnMapInit);
    }

    private void OnMapInit(Entity<DarkPortalExitComponent> ent, ref MapInitEvent args)
    {
        SpawnAtPosition(ReturnPortal, Transform(ent).Coordinates);
    }
}