using Content.Shared._Starlight.Shadekin.Components;
using Content.Shared.Maps;
using Content.Shared.Spawners.Components;
using Content.Shared.Physics;
using Content.Shared.Tag;
using Content.Shared.Teleportation.Components;
using Content.Shared.Warps;
using Content.Shared.Whitelist;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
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
    // Inferus
    [Dependency] private TagSystem _tag = default!;
    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private SharedMapSystem _maps = default!;

    /// <summary>Tag on "The Dark" maps; excluded from fallback arrival points.</summary>
    private static readonly ProtoId<TagPrototype> DarkMapTag = "TheDark";

    private const string ReturnPortalProtoId = "PortalShadekinReturn";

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

        // No links? Warp the subject back to a safe arrival point instead.
        EntityCoordinates? coords = null;

        // Inferus - hubs on station maps (mapper-placed return portals) send
        // their subject home to "The Dark" instead of forwarding them onward.
        if (!IsOnDarkMap(ent))
        {
            coords = FindDarkSpawnPoint() ?? FindPublicArrivalPoint();
        }
        else
        {
            // Inferus - mapper-placed return portals win when any exist.
            var exits = new List<EntityCoordinates>();
            var exitQuery = EntityQueryEnumerator<MetaDataComponent, TransformComponent>();
            while (exitQuery.MoveNext(out var exitUid, out var exitMeta, out var xform))
            {
                if (exitMeta.EntityPrototype?.ID != ReturnPortalProtoId || xform.GridUid is null)
                    continue;

                exits.Add(xform.Coordinates);
            }

            if (exits.Count != 0)
                coords = _random.Pick(exits);
            else
                // Inferus - no return portals placed? Land on a walkable tile off "The Dark" instead of a
                // possibly hazardous warp point.
                coords = FindPublicArrivalPoint();
        }

        if (coords is null)
        {
            // Last resort: a random safe warp point (e.g. on the station).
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

            coords = Transform(_random.Pick(warps)).Coordinates;
        }

        SpawnAtPosition(ent.Comp.ShadekinShadow, coords.Value);
        _transform.SetCoordinates(args.Subject, coords.Value);

        args.Cancel(); // We handled the teleport ourselves.
    }

    /// <summary>
    /// Inferus - true when the hub sits on a "The Dark" map.
    /// </summary>
    private bool IsOnDarkMap(EntityUid ent)
    {
        var xform = Transform(ent);
        return _maps.TryGetMap(xform.MapID, out var map) && _tag.HasTag(map.Value, DarkMapTag);
    }

    /// <summary>
    /// Inferus - picks a random anomaly spawn point on "The Dark", the same points
    /// <c>AnomalyRoutingSystem</c> spawns anomalies at.
    /// </summary>
    private EntityCoordinates? FindDarkSpawnPoint()
    {
        var candidates = new List<EntityCoordinates>();

        var spawnQuery = EntityQueryEnumerator<SpawnPointComponent, TransformComponent>();
        while (spawnQuery.MoveNext(out _, out _, out var xform))
        {
            if (!_maps.TryGetMap(xform.MapID, out var map) || !_tag.HasTag(map.Value, DarkMapTag))
                continue;

            candidates.Add(xform.Coordinates);
        }

        if (candidates.Count == 0)
            return null;

        return _random.Pick(candidates);
    }

    /// <summary>
    /// Inferus - picks a random walkable, non-space tile on any loaded map that isn't "The Dark",
    /// so unlinked hubs land subjects in public-ish areas (bar, maint, departments) instead of next
    /// to hazardous warp points like singularity engines or the nuclear bomb.
    /// </summary>
    private EntityCoordinates? FindPublicArrivalPoint()
    {
        var candidates = new List<EntityCoordinates>();

        var mapQuery = EntityQueryEnumerator<MapComponent>();
        while (mapQuery.MoveNext(out var mapUid, out var map))
        {
            if (map.MapPaused || _tag.HasTag(mapUid, DarkMapTag))
                continue;

            foreach (var grid in _maps.GetAllGrids(map.MapId))
            {
                var tiles = _maps.GetAllTiles(grid, grid.Comp);
                while (tiles.MoveNext(out var tileRef))
                {
                    if (_turf.IsSpace(tileRef.Value) || _turf.IsTileBlocked(tileRef.Value, CollisionGroup.Impassable))
                        continue;

                    candidates.Add(_maps.GridTileToLocal(grid, grid.Comp, tileRef.Value.GridIndices));
                }
            }
        }

        if (candidates.Count == 0)
            return null;

        return _random.Pick(candidates);
    }
}
