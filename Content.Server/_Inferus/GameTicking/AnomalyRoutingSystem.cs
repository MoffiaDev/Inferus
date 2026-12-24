using System.Linq;
using Content.Server.Administration.Managers;
using Content.Server.Administration.Systems;
using Content.Server.Antag.Components;
using Content.Server.GameTicking;
using Content.Server.GameTicking.Events;
using Content.Server.Mind;
using Content.Server.Players.JobWhitelist;
using Content.Server.Players.PlayTimeTracking;
using Content.Server.Roles;
using Content.Server.Station.Systems;
using Content.Shared._Inferus.Mobs.Components;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.GameTicking;
using Content.Shared.Mind;
using Content.Shared.Overlays;
using Content.Shared.Players;
using Content.Shared.Revolutionary.Components;
using Content.Shared.Roles;
using Content.Shared.Spawners.Components;
using Content.Shared.Station.Systems;
using Content.Shared.Tag;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Inferus.GameTicking;

/// <summary>
/// Routes players who spawn jobbed as Anomaly into The Dark instead of the main station.
/// </summary>
public sealed partial class AnomalyRoutingSystem : EntitySystem
{
    [Dependency] private ServerGameTicker _gameTicker = default!;
    [Dependency] private AdminSystem _adminSystem = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private IBanManager _banManager = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private JobWhitelistManager _jobWhitelist = default!;
    [Dependency] private MindSystem _mind = default!;
    [Dependency] private PlayTimeTrackingSystem _playTime = default!;
    [Dependency] private RoleSystem _role = default!;
    [Dependency] private ServerStationJobsSystem _stationJobs = default!;
    [Dependency] private SharedMapSystem _maps = default!;
    [Dependency] private StationSpawningSystem _stationSpawning = default!;
    [Dependency] private TagSystem _tag = default!;

    private const string AnomalyJobId = "Anomaly";

    private static readonly ProtoId<TagPrototype> DarkMapTag = "TheDark";

    /// <summary>Existing Starlight load rules; either one loads one of "The Dark" maps and tags it.</summary>
    private static readonly string[] DarkMapRules = ["TheDarkHideoutSpawn", "TheDarkGardenSpawn"];

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PlayerBeforeSpawnEvent>(OnPlayerBeforeSpawn);
    }

    private void OnPlayerBeforeSpawn(PlayerBeforeSpawnEvent ev)
    {
        if (ev.Handled || ev.JobId != AnomalyJobId)
            return;

        // Mirror the ticker's own job gates so routing never bypasses bans, restrictions,
        // the role whitelist or playtime requirements. On failure we simply do not handle the
        // event; the normal spawn flow re-checks everything and picks another job or rejects.
        if (!IsAnomalyAllowed(ev.Player))
            return;

        var grids = EnsureDarkLoaded();
        if (grids.Count == 0)
        {
            Log.Error($"Could not load \"The Dark\" for {ev.Player.Name}'s Anomaly spawn; falling back to normal spawning.");
            return;
        }

        if (FindDarkSpawnPoint(grids) is not { } coords)
        {
            Log.Error($"\"The Dark\" contains no Anomaly spawn points; falling back to normal spawning for {ev.Player.Name}.");
            return;
        }

        // Spawn directly on The Dark. Station is only used for ID/PDA access resolution; passing the
        // player's station keeps their job access identical to a normal spawn.
        EntityUid? station = ev.Station.IsValid() ? ev.Station : null;
        var mob = _stationSpawning.SpawnPlayerMob(coords, AnomalyJobId, ev.Profile, station);

        // Mirror ServerGameTicker.DoSpawn's mind/role setup so the character is a normal jobbed citizen.
        var data = ev.Player.ContentData();
        if (data is null)
        {
            Del(mob);
            Log.Error($"Anomaly routing for {ev.Player.Name} had no content data; spawned mob deleted.");
            return;
        }

        var mind = _mind.CreateMind(data.UserId, Name(mob));
        _mind.SetUserId(mind, data.UserId);
        _playTime.PlayerRolesChanged(ev.Player);
        _mind.TransferTo(mind, mob);
        _role.MindAddJobRole(mind, silent: false, jobPrototype: AnomalyJobId);
        _adminSystem.UpdatePlayerList(ev.Player);

        // Keep the station's job slot / manifest assignment consistent with a normal spawn.
        if (station is { } stationUid && _proto.TryIndex<JobPrototype>(AnomalyJobId, out var job))
            _stationJobs.TryAssignJob(stationUid, job, ev.Player.UserId);

        // Glowing eyes for the darkness.
        AddComp<AnomalyGlowEyesComponent>(mob);

        // Inferus - anomalies are not valid antagonists
        AddComp<AntagImmuneComponent>(mob);
        AddComp<RevolutionaryImmuneComponent>(mob);
        AddComp<AnomalyConversionImmuneComponent>(mob);

        // Inferus
        var nightVision = EnsureComp<NightVisionComponent>(mob);
        nightVision.Action ??= "ActionToggleNightVision";

        // The ticker skips PlayerSpawnCompleteEvent for handled spawns; re-raise it (directed and
        // broadcast, exactly like the ticker does) so traits and other spawn consumers still apply.
        _gameTicker.PlayersJoinedRoundNormally++;
        var aev = new PlayerSpawnCompleteEvent(mob,
            ev.Player,
            AnomalyJobId,
            ev.LateJoin,
            false,
            _gameTicker.PlayersJoinedRoundNormally,
            ev.Station,
            ev.Profile);
        RaiseLocalEvent(mob, aev, true);

        // Handled: the ticker will call PlayerJoinGame for us and skip its own spawning.
        ev.Handled = true;

        _adminLog.Add(ev.LateJoin ? LogType.LateJoin : LogType.RoundStartJoin, LogImpact.Medium,
            $"Player {ev.Player.Name} was routed as {AnomalyJobId} into \"The Dark\" with {ToPrettyString(mob):entity}.");
    }

    /// <summary>
    /// Re-checks every gate the ticker would apply to an explicit Anomaly job request.
    /// </summary>
    private bool IsAnomalyAllowed(ICommonSession player)
    {
        var job = new ProtoId<JobPrototype>(AnomalyJobId);

        var restricted = new HashSet<ProtoId<JobPrototype>>();
        var disallowedEv = new GetDisallowedJobsEvent(player, restricted);
        RaiseLocalEvent(ref disallowedEv);

        var jobBans = _banManager.GetJobBans(player.UserId);
        if (jobBans != null)
            restricted.UnionWith(jobBans);

        if (restricted.Contains(job))
            return false;

        if (!_jobWhitelist.IsAllowed(player, job))
            return false;

        return _playTime.IsAllowed(player, job);
    }

    /// <summary>
    /// Returns the grids of the already-loaded "The Dark" map, loading one (Hideout or Garden at random)
    /// via the existing Starlight load rules if it isn't loaded yet.
    /// </summary>
    private List<EntityUid> EnsureDarkLoaded()
    {
        var grids = GetDarkGrids();
        if (grids.Count > 0)
            return grids;

        var rule = _random.Pick(DarkMapRules);
        if (_gameTicker.AddGameRule(rule) is null)
        {
            Log.Error($"Gamerule {rule} was ignored; cannot load \"The Dark\" for Anomaly spawning.");
            return [];
        }

        // AddGameRule initializes the rule entity synchronously, which loads the map and tags it.
        return GetDarkGrids();
    }

    private List<EntityUid> GetDarkGrids()
    {
        var query = EntityQueryEnumerator<MapComponent>();
        while (query.MoveNext(out var mapUid, out var map))
        {
            if (map.MapPaused || !_tag.HasTag(mapUid, DarkMapTag))
                continue;

            return _maps.GetAllGrids(map.MapId).Select(x => x.Owner).ToList();
        }

        return [];
    }

    /// <summary>
    /// Picks a random <c>SpawnPointAnomaly</c> marker position on The Dark's grids.
    /// </summary>
    private EntityCoordinates? FindDarkSpawnPoint(List<EntityUid> grids)
    {
        var gridSet = new HashSet<EntityUid>(grids);
        var candidates = new List<EntityCoordinates>();

        var query = EntityQueryEnumerator<SpawnPointComponent, TransformComponent>();
        while (query.MoveNext(out _, out _, out var xform))
        {
            if (xform.GridUid is { } grid && gridSet.Contains(grid))
                candidates.Add(xform.Coordinates);
        }

        if (candidates.Count == 0)
            return null;

        return _random.Pick(candidates);
    }
}
