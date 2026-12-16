using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.Fluids;
using Content.Shared.Forensics.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Timing;

namespace Content.Shared._Inferus.Ejaculation;

public sealed partial class EjaculationSystem : EntitySystem
{
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPuddleSystem _puddle = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private PullingSystem _pull = default!;

    private const float EjaculationDelay = 1.5f;
    
    public static readonly FixedPoint2 DefaultProportion = 0.7f;
    public static readonly FixedPoint2 MinimumProportion = 0.1f;
    public static readonly FixedPoint2 MaximumProportion = 1f;
    
    public static readonly FixedPoint2 DefaultCapacity = 20f;
    public static readonly FixedPoint2 MinimumCapacity = 5f;
    public static readonly FixedPoint2 MaximumCapacity = 7500f;
    
    public static readonly FixedPoint2 DefaultRecovery = 0.3f;
    public static readonly FixedPoint2 MinimumRecovery = 0.1f;
    public static readonly FixedPoint2 MaximumRecovery = 50f;

    public override void Update(float frameTime)
    {
        var query = EntityQueryEnumerator<EjaculationComponent, DnaComponent>();
        while (query.MoveNext(out var ent, out var ejac, out var dna))
        {
            if (ejac.NextUpdate > _timing.CurTime) continue;

            ejac.NextUpdate = _timing.CurTime + ejac.UpdateInterval;

            if (!ejac.Solution.HasValue && !_solution.ResolveSolution(ent, ejac.SolutionName, ref ejac.Solution)) continue;
            _solution.SetCapacity(ejac.Solution.Value, ejac.EjaculationCapacity);
            _solution.AddSolution(ejac.Solution.Value, new(
                ejac.EjaculationReagent.Prototype(),
                ejac.EjaculationRecovery,
                new() { new DnaData { DNA = dna.DNA ?? "" } }
            ));
        }
    }

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<EjaculationComponent> ent, ref MapInitEvent ev)
        => _solution.EnsureSolution(ent.Owner, ent.Comp.SolutionName, out _);

    [SubscribeLocalEvent]
    private void OnDelayedEjaculate(Entity<EjaculationComponent> ent, ref DelayedEjaculateEvent ev)
    {
        if (!ev.Cancelled && ev.User == ent.Owner) MakeEjaculate(ent);
    }

    public void MakeEjaculate(Entity<EjaculationComponent> ent)
    {
        if (!ent.Comp.Solution.HasValue &&
            !_solution.ResolveSolution(ent.Owner, ent.Comp.SolutionName, ref ent.Comp.Solution))
        {
            Log.Warning($"Entity {ent.Owner} failed to ejaculate, solution could not be resolved");
            return;
        }


        var sourceSolution = ent.Comp.Solution.Value;
        var splitSolution =
            _solution.SplitSolution(sourceSolution, sourceSolution.Comp.Solution.Volume * ent.Comp.EjaculationProportion);

        if (
            splitSolution.Volume > 0 &&
            _pull.GetPulling(ent) is { } pulledEnt &&
            TryComp<SolutionManagerComponent>(pulledEnt, out var solMan) &&
            _solution.TryGetSolution(
                new Entity<SolutionManagerComponent?>(pulledEnt, solMan),
                "metabolites",
                out var stomach
            )
        )
            _solution.TryTransferSolution(stomach.Value, splitSolution, splitSolution.Volume);

        if (
            splitSolution.Volume > 0 &&
            _hands.TryGetActiveItem(ent.Owner, out var item) &&
            TryComp<SolutionComponent>(item.Value, out var targetSol) &&
            HasComp<RefillableSolutionComponent>(item)
        )
            _solution.TryTransferSolution(new(item.Value, targetSol), splitSolution, splitSolution.Volume);

        if (splitSolution.Volume > 0)
            _puddle.TrySpillAt(ent, splitSolution, out _);

        if (_net.IsServer)
            _audio.PlayPvs(ent.Comp.Sound, ent);

        var userName = Identity.Entity(ent, EntityManager);
        _popup.PopupEntity(Loc.GetString("popup-ejaculate", ("name", userName)), ent, PopupType.Medium);
    }
    
    // TODO: Remove the verb when we have a more in-depth sex system in place
    [SubscribeLocalEvent]
    private void OnGetVerbs(Entity<EjaculationComponent> ent, ref GetVerbsEvent<Verb> ev)
    {
        if (ev.Target != ent.Owner) return;

        Verb verb = new()
        {
            Act = () =>
            {
                var doAfter = new DoAfterArgs(EntityManager, ent, EjaculationDelay, new DelayedEjaculateEvent(), ent)
                {
                    BreakOnMove = true,
                    BreakOnWeightlessMove = true,
                    BreakOnDamage = true,
                };
                _doAfter.TryStartDoAfter(doAfter);
            },
            Text = Loc.GetString("ejaculate-verb"),
        };
        ev.Verbs.Add(verb);
    }

    public static EjaculationReagentType TypeFromPrototype(ProtoId<ReagentPrototype> proto)
        => proto.Id switch
        {
            "INFCum" => EjaculationReagentType.Cum,
            "Oil" => EjaculationReagentType.Oil,
            "SpaceDrugs" => EjaculationReagentType.SpaceDrugs,
            "Slime" => EjaculationReagentType.Slime,
            "JuiceThatMakesYouWeh" => EjaculationReagentType.JuiceThatMakesYouWeh,
            "Sap" => EjaculationReagentType.Sap,
            "SpaceLube" => EjaculationReagentType.SpaceLube,
            _ => EjaculationReagentType.Cum
        };
}

[Serializable, NetSerializable]
public sealed partial class DelayedEjaculateEvent : SimpleDoAfterEvent;

public enum EjaculationReagentType
{
    Cum,
    Oil,
    SpaceDrugs,
    Slime,
    JuiceThatMakesYouWeh,
    Sap,
    SpaceLube,
    _Max
}

public static class EjacReagentTypeExt
{
    public static ProtoId<ReagentPrototype> Prototype(this EjaculationReagentType self)
        => self switch
        {
            EjaculationReagentType.Cum => "INFCum",
            EjaculationReagentType.Oil => "Oil",
            EjaculationReagentType.SpaceDrugs => "SpaceDrugs",
            EjaculationReagentType.Slime => "Slime",
            EjaculationReagentType.JuiceThatMakesYouWeh => "JuiceThatMakesYouWeh",
            EjaculationReagentType.Sap => "Sap",
            EjaculationReagentType.SpaceLube => "SpaceLube",
            _ => "INFCum"
        };
}