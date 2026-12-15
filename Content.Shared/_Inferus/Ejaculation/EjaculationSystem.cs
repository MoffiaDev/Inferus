using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.DoAfter;
using Content.Shared.Fluids;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.IdentityManagement;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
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

    public override void Update(float frameTime)
    {
        var query = EntityQueryEnumerator<EjaculationComponent>();
        while (query.MoveNext(out var ent, out var ejac))
        {
            if (ejac.NextUpdate > _timing.CurTime) continue;

            ejac.NextUpdate = _timing.CurTime + ejac.UpdateInterval;

            if (!ejac.Solution.HasValue && !_solution.ResolveSolution(ent, ejac.SolutionName, ref ejac.Solution)) continue;
            _solution.SetCapacity(ejac.Solution.Value, ejac.SolutionCapacity);
            _solution.AddSolution(ejac.Solution.Value, new(ejac.FillReagent.Prototype, ejac.RegenerationSpeed, ejac.FillReagent.Data));
        }
    }

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<EjaculationComponent> ent, ref MapInitEvent ev)
        => _solution.EnsureSolution(ent.Owner, ent.Comp.SolutionName, out _);

    [SubscribeLocalEvent]
    private void OnDelayedEjaculate(Entity<EjaculationComponent> ent, ref DelayedEjaculateEvent ev)
    {
        if (ev.Target == ent) MakeEjaculate(ent);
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

    private const float EjaculationDelay = 1.5f;

    // TODO: Remove the verb when we have a more in-depth sex system in place
    [SubscribeLocalEvent]
    private void OnEjaculate(Entity<EjaculationComponent> ent, ref GetVerbsEvent<Verb> ev)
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
}

[Serializable, NetSerializable]
public sealed partial class DelayedEjaculateEvent : SimpleDoAfterEvent;
