using System.Linq;
using Content.Server.GameTicking.Rules.Components;
using Content.Shared.GameTicking.Rules.Components; // Inferus - DynamicRuleComponent
using Content.Server.GridPreloader;
using Content.Server.StationEvents.Events;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Components;
using Content.Shared.Tag; // Inferus - MapTag support
using Content.Shared._Starlight.CCVar; // Inferus - DisableLoadMapRule cvar
using Content.Shared._Starlight.GameTicking.Rules; // Inferus - SubRuleComponent
using Robust.Shared.Prototypes; // Inferus - ProtoId<TagPrototype> for MapTag
using Robust.Server.GameObjects;
using Robust.Shared.Configuration; // Inferus
using Robust.Shared.EntitySerialization;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components; // Inferus - MapComponent query
using Robust.Shared.Utility;

namespace Content.Server.GameTicking.Rules;

/// <summary>
/// Handler for rules that load maps when they're added.
/// </summary>
/// <seealso cref="LoadMapRuleComponent"/>
public sealed partial class LoadMapRuleSystem : StationEventSystem<LoadMapRuleComponent>
{
    [Dependency] private MapSystem _map = default!;
    [Dependency] private MapLoaderSystem _mapLoader = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private GridPreloaderSystem _gridPreloader = default!;
    // Inferus - Start
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private SharedMapSystem _maps = default!;
    [Dependency] private TagSystem _tag = default!;
    [Dependency] private EntityManager _entMan = default!;
    [Dependency] private DynamicRuleSystem _dynamicRule = default!;
    // Inferus - End

    protected override void Added(Entity<LoadMapRuleComponent, GameRuleComponent> ent, ref GameRuleAddedEvent args)
    {
        var loadMap = ent.Comp1;

#pragma warning disable CS0618 // Enabling compatibility behaviour, remove block when PreloadedGrid is removed.
        if (loadMap.PreloadedGrid != null && !_gridPreloader.PreloadingEnabled)
        {
            // Preloading will never work if it's disabled, duh
            Log.Debug($"Immediately ending {ToPrettyString(ent.Owner):rule} as preloading grids is disabled by cvar.");
            ForceEndSelf((ent.Owner, ent.Comp2));
            return;
        }
#pragma warning restore CS0618

        // Inferus - Start
        if (_cfg.GetCVar(StarlightCCVars.DisableLoadMapRule))
        {
            // If map loading is explicitly disabled, end the rule rather than leaving it partially initialized.
            // This avoids dependent systems (e.g. antag spawn location selection via RuleGrids) running with no map data.
            Log.Debug($"Immediately ending {ToPrettyString(ent.Owner):rule} as map loading is disabled by cvar.");
            ForceEndSelf((ent.Owner, ent.Comp2));
            return;
        }

        if (loadMap.MapTag.HasValue && LoadMapTag(ent, ref args, loadMap.MapTag.Value))
            return;
        // Inferus - End

        MapId mapId;
        IReadOnlyList<EntityUid> grids;
        if (loadMap.GameMap != null)
        {
            // Component has one of three modes, only one of the three fields should ever be populated.
            DebugTools.AssertNull(loadMap.MapPath);
            DebugTools.AssertNull(loadMap.GridPath);
            AssertPreloadedGridIsNull(loadMap);

            var gameMap = ProtoMan.Index(loadMap.GameMap.Value);
            grids = GameTicker.LoadGameMap(gameMap, out mapId, null);
            Log.Info($"Created map {mapId} for {ToPrettyString(ent.Owner):rule}");
        }
        else if (loadMap.MapPath is { } path)
        {
            DebugTools.AssertNull(loadMap.GridPath);
            AssertPreloadedGridIsNull(loadMap);

            var opts = DeserializationOptions.Default with { InitializeMaps = true };
            if (!_mapLoader.TryLoadMap(path, out var map, out var gridSet, opts))
            {
                Log.Error($"Failed to load map from {path}!");
                ForceEndSelf((ent.Owner, ent.Comp2));
                return;
            }

            grids = gridSet.Select(x => x.Owner).ToList();
            mapId = map.Value.Comp.MapId;

            // Inferus - tag the loaded map so a later rule with the same tag
            // reuses this map instead of loading another copy (LoadMapTag above).
            if (loadMap.MapTag is { } mapTag)
                _tag.AddTag(map.Value, mapTag);
        }
        else if (loadMap.GridPath is { } gPath)
        {
            AssertPreloadedGridIsNull(loadMap);

            // I fucking love it when "map paths" choses to ar
            _map.CreateMap(out mapId);
            var opts = DeserializationOptions.Default with { InitializeMaps = true };
            if (!_mapLoader.TryLoadGrid(mapId, gPath, out var grid, opts))
            {
                Log.Error($"Failed to load grid from {gPath}!");
                ForceEndSelf((ent.Owner, ent.Comp2));
                return;
            }

            grids = new List<EntityUid> { grid.Value.Owner };
        }
#pragma warning disable CS0618 // Enabling compatibility behaviour, remove block when PreloadedGrid is removed.
        else if (loadMap.PreloadedGrid is { } preloaded)
#pragma warning restore CS0618
        {
            // TODO: If there are no preloaded grids left, any rule announcements will still go off!
            if (!_gridPreloader.TryGetPreloadedGrid(preloaded, out var loadedShuttle))
            {
                Log.Error($"Failed to get a preloaded grid with {preloaded}!");
                ForceEndSelf((ent.Owner, ent.Comp2));
                return;
            }

            var mapUid = _map.CreateMap(out mapId, runMapInit: false);
            _transform.SetParent(loadedShuttle.Value, mapUid);
            grids = new List<EntityUid>() { loadedShuttle.Value };
            _map.InitializeMap(mapUid);
        }
        else
        {
            Log.Error($"No valid map prototype or map path associated with the rule {ToPrettyString(ent.Owner)}");
            ForceEndSelf((ent.Owner, ent.Comp2));
            return;
        }

        var ev = new RuleLoadedGridsEvent(mapId, grids);
        RaiseLocalEvent(ent, ref ev);

        PropagateLoadEvent(ent.Owner, mapId, grids); // Inferus

        base.Added(ent, ref args);
    }

    // Inferus - Start

    /// <summary>
    /// Recursively propagate the load event up the rule tree.
    /// </summary>
    private void PropagateLoadEvent(EntityUid child, MapId mapId, IReadOnlyList<EntityUid> grids)
    {
        var dynamicRules = _entMan.AllEntityQueryEnumerator<DynamicRuleComponent>();
        while (dynamicRules.MoveNext(out var uid, out var comp))
        {
            if (_dynamicRule.Rules((uid, (DynamicRuleComponent?)comp)).Contains(child)) {
                var ev = new RuleLoadedGridsEvent(mapId, grids);
                RaiseLocalEvent(uid, ref ev);
                PropagateLoadEvent(uid, mapId, grids);
                break;
            }
        }
        var parentRules = _entMan.AllEntityQueryEnumerator<SubRuleComponent>();
        while (parentRules.MoveNext(out var uid, out var comp))
        {
            if (comp.Rules.Contains(child)) {
                var ev = new RuleLoadedGridsEvent(mapId, grids);
                RaiseLocalEvent(uid, ref ev);
                PropagateLoadEvent(uid, mapId, grids);
                break;
            }
        }
    }

    /// <summary>
    /// If an already-loaded, unpaused map carries <paramref name="mapTag"/>, reuse it for this rule instead of
    /// loading <see cref="LoadMapRuleComponent.MapPath"/> again.
    /// </summary>
    private bool LoadMapTag(Entity<LoadMapRuleComponent, GameRuleComponent> ent, ref GameRuleAddedEvent args, ProtoId<TagPrototype> mapTag)
    {
        MapId mapId;
        IReadOnlyList<EntityUid> grids;

        if (ent.Comp1.MapPath is { } path)
        {
            var query = EntityQueryEnumerator<MapComponent>();
            while (query.MoveNext(out var mapuid, out var mapcomp))
            {
                if (mapcomp.MapPaused)
                    continue;

                if (_tag.HasTag(mapuid, mapTag))
                {
                    mapId = mapcomp.MapId;

                    var gridSet = _maps.GetAllGrids(mapcomp.MapId).ToList();
                    grids = gridSet.Select(x => x.Owner).ToList();

                    var ev = new RuleLoadedGridsEvent(mapId, grids);
                    RaiseLocalEvent(ent, ref ev);

                    PropagateLoadEvent(ent.Owner, mapId, grids);

                    base.Added(ent, ref args);

                    return true;
                }
            }
        }
        return false;
    }

    // Inferus - End

    /// <summary>
    /// Asserting that <paramref name="loadMap"/> has a null value for <see cref="LoadMapRuleComponent.PreloadedGrid"/>
    /// </summary>
    /// <remarks>
    /// Function to suppress warnings without injecting pragma statements everywhere.
    /// </remarks>
    private void AssertPreloadedGridIsNull(LoadMapRuleComponent loadMap)
    {
#pragma warning disable CS0618 // Enabling compatibility behaviour, remove block when PreloadedGrid is removed.
        DebugTools.AssertNull(loadMap.PreloadedGrid);
#pragma warning restore CS0618
    }
}
