using Content.Server._Inferus.Pursuer.Components;
using Content.Server.Shuttles.Components;
using Content.Server.Station.Systems;
using Content.Shared.Antag;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.GameTicking.Components;
using Content.Shared.GameTicking.Rules;
using Content.Shared.Ghost.Components;
using Content.Shared.Humanoid;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mind;
using Content.Shared.Objectives.Components;
using Content.Shared.Popups;
using Content.Shared.Roles.Jobs;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Inferus.Pursuer;

/// <summary>
/// Handles the Pursuer midround antagonist.
/// When the rule's antag is assigned, a random crewmember is picked as the target,
/// warned, and has FTL disruption placed around them. The Pursuer must kill the target
/// before its hunt timer runs out, or the Pursuer destabilizes and acidifies.
/// </summary>
public sealed partial class PursuerRuleSystem : GameRuleSystem<PursuerRuleComponent>
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedJobSystem _jobs = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private ServerStationSystem _station = default!;

    // Per-session spawn picks, so a retried location request lands on the same station tile.
    private readonly Dictionary<NetUserId, MapCoordinates> _spawnLocations = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PursuerRuleComponent, AfterAntagEntitySelectedEvent>(OnAntagAssigned);
        SubscribeLocalEvent<PursuerRuleComponent, AntagSelectLocationEvent>(OnSelectLocation);
        SubscribeLocalEvent<PursuerTargetComponent, MobStateChangedEvent>(OnTargetMobStateChanged);
        SubscribeLocalEvent<PursuerComponent, MobStateChangedEvent>(OnPursuerMobStateChanged);
    }

    private void OnAntagAssigned(Entity<PursuerRuleComponent> rule, ref AfterAntagEntitySelectedEvent args)
    {
        if (rule.Comp.State != PursuerState.Idle)
            return;

        var pursuer = args.EntityUid;
        if (!Exists(pursuer))
            return;

        rule.Comp.Pursuer = pursuer;
        rule.Comp.TimeRemaining = rule.Comp.HuntDuration;
        _spawnLocations.Clear();

        _damageable.SetDamageModifierSetId(pursuer, rule.Comp.DamageModifierSet);

        var target = PickTarget(args.Session);
        if (target is not { } targetUid)
        {
            Log.Warning($"Pursuer rule {ToPrettyString(rule.Owner)} could not find a target.");
            rule.Comp.State = PursuerState.Hunting;
            return;
        }

        rule.Comp.Target = targetUid;
        rule.Comp.State = PursuerState.Hunting;

        EnsureComp<PursuerTargetComponent>(targetUid);

        // Give the Pursuer a formal kill objective naming its victim. The override
        // must be set before assignment: PickSpecificPerson reads it synchronously.
        var targetOverride = EnsureComp<TargetOverrideComponent>(pursuer);
        targetOverride.Target = targetUid;

        if (_mind.TryGetMind(pursuer, out var pursuerMindId, out var pursuerMind)
            && !_mind.TryAddObjective(pursuerMindId, pursuerMind, rule.Comp.KillObjective))
            Log.Warning($"Pursuer rule {ToPrettyString(rule.Owner)} failed to assign its kill objective.");

        // Disrupt FTL around the target so they can't simply flee off-station
        EnsureComp<FTLExclusionComponent>(targetUid, out var exclusion);
        exclusion.Range = rule.Comp.FTLOuterRadius;

        // Warn the target!!
        var warn = Loc.GetString("pursuer-hunted-popup");
        _popup.PopupEntity(warn, targetUid, targetUid, PopupType.LargeCaution);

        if (TryComp<ActorComponent>(targetUid, out var targetActor))
            _audio.PlayGlobal(new SoundPathSpecifier("/Audio/Misc/delta.ogg"), targetActor.PlayerSession);

        // Tell the Pursuer who its poor schmuck is
        var targetName = Loc.GetString("pursuer-target-unknown");
        var targetJob = Loc.GetString("pursuer-target-unknown-job");
        if (_mind.TryGetMind(targetUid, out var mindId, out _))
        {
            targetName = Name(targetUid);
            if (_jobs.MindTryGetJob(mindId, out var job))
                targetJob = Loc.GetString(job.Name);
        }

        _popup.PopupEntity(Loc.GetString("pursuer-target-info", ("target", targetName), ("job", targetJob)),
            pursuer, pursuer, PopupType.Medium);
    }

    private void OnSelectLocation(Entity<PursuerRuleComponent> ent, ref AntagSelectLocationEvent args)
    {
        // The deferred character choice asks for a location again when the body finally spawns;
        // cache the pick per session so the retry lands on the same station tile.
        if (args.Session is { } cachedSession && _spawnLocations.TryGetValue(cachedSession.UserId, out var cached))
        {
            args.Coordinates.Add(cached);
            return;
        }

        // The Pursuer hunts crew, so it spawns on the station itself;
        // a character cannot survive in space.
        if (!_station.TryFindRandomTile(out _, out _, out _, out var coords))
        {
            Log.Warning($"Pursuer rule {ToPrettyString(ent.Owner)} could not find a station tile to spawn on.");
            ForceEndSelf(ent.Owner);
            return;
        }

        var mapCoords = _transform.ToMapCoordinates(coords);
        args.Coordinates.Add(mapCoords);

        if (args.Session is { } session)
            _spawnLocations[session.UserId] = mapCoords;
    }

    /// <summary>
    /// Picks a random living crewmember to be the Pursuer's target.
    /// </summary>
    private EntityUid? PickTarget(ICommonSession? pursuerSession)
    {
        var candidates = new List<EntityUid>();
        var query = EntityQueryEnumerator<ActorComponent>();
        while (query.MoveNext(out var uid, out var actor))
        {
            if (pursuerSession != null && actor.PlayerSession.UserId == pursuerSession.UserId)
                continue;

            if (HasComp<GhostComponent>(uid))
                continue;

            if (!HasComp<HumanoidProfileComponent>(uid))
                continue;

            if (TryComp<MobStateComponent>(uid, out var mobState) && mobState.CurrentState != MobState.Alive)
                continue;

            candidates.Add(uid);
        }

        if (candidates.Count == 0)
            return null;

        return _random.Pick(candidates);
    }

    private void OnTargetMobStateChanged(Entity<PursuerTargetComponent> target, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead)
            return;

        if (FindActiveRule() is not { } rule || rule.Comp.Target != target)
            return;

        if (rule.Comp.State != PursuerState.Hunting)
            return;

        rule.Comp.State = PursuerState.TargetEliminated;
        rule.Comp.AcidifyTimer = rule.Comp.AcidifyDelay;

        if (rule.Comp.Pursuer is { } pursuer && Exists(pursuer))
            _popup.PopupEntity(Loc.GetString("pursuer-objective-complete"), pursuer, pursuer, PopupType.MediumCaution);

        ClearTarget(rule);
    }

    private void OnPursuerMobStateChanged(Entity<PursuerComponent> pursuer, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead)
            return;

        if (FindActiveRule() is not { } rule || rule.Comp.Pursuer != pursuer)
            return;

        if (rule.Comp.State is not (PursuerState.Hunting or PursuerState.TargetEliminated))
            return;

        rule.Comp.State = PursuerState.Escaped;

        if (rule.Comp.Target is { } target && Exists(target))
            _popup.PopupEntity(Loc.GetString("pursuer-defeated-popup"), target, target, PopupType.MediumCaution);

        ClearTarget(rule);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<PursuerRuleComponent, GameRuleComponent>();
        while (query.MoveNext(out var uid, out var rule, out var gameRule))
        {
            if (!GameTicker.IsGameRuleActive((uid, gameRule)))
                continue;

            TickRule((uid, rule), frameTime);
        }
    }

    private void TickRule(Entity<PursuerRuleComponent> rule, float frameTime)
    {
        switch (rule.Comp.State)
        {
            case PursuerState.Hunting:
                TickHuntTimer(rule, frameTime);
                break;
            case PursuerState.TargetEliminated or PursuerState.Acidifying:
                rule.Comp.AcidifyTimer -= TimeSpan.FromSeconds(frameTime);
                if (rule.Comp.AcidifyTimer <= TimeSpan.Zero)
                {
                    rule.Comp.State = PursuerState.Done;
                    if (rule.Comp.Pursuer is { } ent && Exists(ent))
                        Acidify(ent);
                }
                break;
        }
    }

    private void TickHuntTimer(Entity<PursuerRuleComponent> rule, float frameTime)
    {
        // h-h-h-hurry up
        var scale = 1f;
        if (rule.Comp.Pursuer is { } pursuer && rule.Comp.Target is { } target
            && Exists(pursuer) && Exists(target))
        {
            var pursuerXform = Transform(pursuer);
            var targetXform = Transform(target);
            if (pursuerXform.MapID == targetXform.MapID)
            {
                var dist = (_transform.GetWorldPosition(pursuerXform) - _transform.GetWorldPosition(targetXform)).Length();
                if (dist > rule.Comp.FarDistanceThreshold)
                    scale = rule.Comp.FarTimeMultiplier;
            }
        }

        rule.Comp.TimeRemaining -= TimeSpan.FromSeconds(frameTime * scale);
        if (rule.Comp.TimeRemaining > TimeSpan.Zero)
            return;

        rule.Comp.State = PursuerState.Acidifying;
        rule.Comp.AcidifyTimer = rule.Comp.AcidifyDelay;

        if (rule.Comp.Pursuer is { } ent && Exists(ent))
            _popup.PopupEntity(Loc.GetString("pursuer-timer-expired"), ent, ent, PopupType.LargeCaution);
    }

    private static readonly ProtoId<DamageGroupPrototype> BruteDamageGroup = "Brute";

    /// <summary>
    /// Kills the Pursuer with massive damage; its death acidifier implant cleans up the body.
    /// </summary>
    private void Acidify(EntityUid pursuer)
    {
        var damage = new DamageSpecifier(_proto.Index(BruteDamageGroup), 10000f);
        _damageable.TryChangeDamage(pursuer, damage, ignoreResistances: true);
    }

    private Entity<PursuerRuleComponent>? FindActiveRule()
    {
        var query = EntityQueryEnumerator<PursuerRuleComponent, GameRuleComponent>();
        while (query.MoveNext(out var uid, out var rule, out var gameRule))
        {
            if (!GameTicker.IsGameRuleActive((uid, gameRule)))
                continue;

            return (uid, rule);
        }

        return null;
    }

    private void ClearTarget(Entity<PursuerRuleComponent> rule)
    {
        if (rule.Comp.Target is not { } target)
            return;

        RemComp<PursuerTargetComponent>(target);
        RemComp<FTLExclusionComponent>(target);
        rule.Comp.Target = null;
    }

    protected override void Ended(Entity<PursuerRuleComponent> rule, ref GameRuleEndedEvent args)
    {
        base.Ended(rule, ref args);

        if (rule.Comp.Target is { } target)
        {
            RemComp<PursuerTargetComponent>(target);
            RemComp<FTLExclusionComponent>(target);
        }

        rule.Comp.State = PursuerState.Done;
    }
}
