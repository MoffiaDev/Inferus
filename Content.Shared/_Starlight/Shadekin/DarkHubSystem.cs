using Content.Shared._Starlight.Shadekin.Components;
using Content.Shared.Teleportation.Components;
using Content.Shared.Warps;
using Content.Shared.Whitelist;
using Robust.Shared.Network;
using Robust.Shared.Random;

namespace Content.Shared._Starlight.Shadekin;

/// <summary>
/// Handles traversal of the dark hub portals
/// </summary>
public sealed partial class DarkHubSystem : EntitySystem
{
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private INetManager _netMan = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<DarkHubComponent, OnAttemptPortalEvent>(OnAttemptPortal);
    }

    private void OnAttemptPortal(Entity<DarkHubComponent> ent, ref OnAttemptPortalEvent args)
    {
        if (_netMan.IsClient) // Never predict random teleports.
        {
            args.Cancel();
            return;
        }

        // A hub with linked portals behaves like a normal portal network; let the portal system handle it.
        if (TryComp<LinkedEntityComponent>(ent, out var link) && link.LinkedEntities.Count != 0)
            return;

        // No links? Warp the subject back to a random safe warp point (e.g. on the station) instead.
        var warps = new HashSet<EntityUid>();
        var query = EntityQueryEnumerator<WarpPointComponent>();
        while (query.MoveNext(out var warpEnt, out var warpPoint))
        {
            if (warpEnt == ent.Owner
                || _whitelist.IsWhitelistPass(warpPoint.Blacklist, warpEnt)
                || warpPoint.Location is null)
                continue;

            warps.Add(warpEnt);
        }

        if (warps.Count == 0)
        {
            Log.Warning($"Dark hub {ToPrettyString(ent)} found no safe warp points to send {ToPrettyString(args.Subject)} to.");
            return;
        }

        var target = _random.Pick(warps);
        var coords = Transform(target).Coordinates;

        SpawnAtPosition(ent.Comp.ShadekinShadow, coords);
        _transform.SetCoordinates(args.Subject, coords);

        args.Cancel(); // We handled the teleport ourselves.
    }
}
