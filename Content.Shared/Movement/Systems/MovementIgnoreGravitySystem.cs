using Content.Shared.Gravity;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Events;

namespace Content.Shared.Movement.Systems;

public sealed partial class MovementIgnoreGravitySystem : EntitySystem
{
    [Dependency] SharedGravitySystem _gravity = default!;
    public override void Initialize()
    {
        SubscribeLocalEvent<MovementAlwaysTouchingComponent, CanWeightlessMoveEvent>(OnWeightless);
        SubscribeLocalEvent<MovementIgnoreGravityComponent, IsWeightlessEvent>(OnIsWeightless);
        SubscribeLocalEvent<MovementIgnoreGravityComponent, ComponentStartup>(OnComponentStartup);
        // Inferus - refresh weightless status when a flying mob's state changes so it falls out of crit
        SubscribeLocalEvent<MovementIgnoreGravityComponent, MobStateChangedEvent>(OnMobStateChanged);
    }

    private void OnWeightless(Entity<MovementAlwaysTouchingComponent> entity, ref CanWeightlessMoveEvent args)
    {
        args.CanMove = true;
    }

    private void OnIsWeightless(Entity<MovementIgnoreGravityComponent> entity, ref IsWeightlessEvent args)
    {
        // Inferus - flying mobs in crit (or dead) lose their flight; we leave the event unhandled so
        // gravity falls back to the grid/map, meaning they fall on gravity grids but stay weightless on no-gravity grids
        if (TryComp<MobStateComponent>(entity, out var mobState) && mobState.CurrentState != MobState.Alive)
            return;

        // We don't check if the event has been handled as this component takes precedent over other things.

        args.IsWeightless = entity.Comp.Weightless;
        args.Handled = true;
    }

    // Inferus - recompute weightlessness whenever a flying mob's mob state changes (e.g. into or out of crit)
    private void OnMobStateChanged(Entity<MovementIgnoreGravityComponent> entity, ref MobStateChangedEvent args)
    {
        _gravity.RefreshWeightless(entity.Owner);
    }

    private void OnComponentStartup(Entity<MovementIgnoreGravityComponent> entity, ref ComponentStartup args)
    {
        EnsureComp<GravityAffectedComponent>(entity);
        _gravity.RefreshWeightless(entity.Owner, entity.Comp.Weightless);
    }
}
