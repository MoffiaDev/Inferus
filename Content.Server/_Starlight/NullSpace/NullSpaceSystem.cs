using System.Linq;
using Content.Server._DV.CosmicCult.Components;
using Content.Server._Starlight.Bluespace;
using Content.Server.Ghost;
using Content.Shared._Starlight.NullSpace;
using Content.Shared.Atmos;
using Content.Shared.Eye;
using Content.Shared.Gravity;
using Content.Shared.Hands;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction.Components;
using Content.Shared.Inventory.VirtualItem;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.NPC.Components;
using Content.Shared.NPC.Systems;
using Content.Shared.Shuttles.Components;
using Content.Shared.Stealth;
using Content.Shared.Stealth.Components;
using Content.Shared.Stunnable;
using Robust.Server.GameObjects;
using Robust.Server.Player;
using Robust.Shared.GameObjects;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.NullSpace;

/// <summary>
/// Server side of nullspace: visibility, stealth, faction suppression, and item handling while phased out.
/// </summary>
public sealed partial class NullSpaceSystem : SharedNullSpaceSystem
{
    [Dependency] private VisibilitySystem _visibilitySystem = default!;
    [Dependency] private SharedStealthSystem _stealth = default!;
    [Dependency] private EyeSystem _eye = default!;
    [Dependency] private NpcFactionSystem _factions = default!;
    [Dependency] private PullingSystem _pulling = default!;
    [Dependency] private SharedVirtualItemSystem _virtualItem = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private NullSpacePhaseSystem _phaseSystem = default!;
    [Dependency] private SharedGravitySystem _gravity = default!;

    public override void Initialize()
    {
        base.Initialize();
        // ComponentInit, not MapInit: entities are phased at runtime.
        SubscribeLocalEvent<NullSpaceComponent, ComponentInit>(OnStartup);
        SubscribeLocalEvent<NullSpaceComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<NullSpaceComponent, ComponentRemove>(OnRemove);
        SubscribeLocalEvent<NullSpaceComponent, AtmosExposedGetAirEvent>(OnExpose);
        SubscribeLocalEvent<NullSpaceComponent, VirtualItemDeletedEvent>(OnVirtualItemDeleted);
        SubscribeLocalEvent<NullSpaceComponent, NullSpaceShuntEvent>(NullSpaceShunt);

        _player.PlayerStatusChanged += OnPlayerStatusChanged;
    }

    // We do this to prevent a softlock due to the visibility system.
    private void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs args)
    {
        if (args.NewStatus != SessionStatus.Disconnected)
            return;

        if (args.Session.AttachedEntity is not { } attached ||
            !TryComp<NullSpaceComponent>(attached, out var nullspacecomp))
            return;

        SpawnAtPosition(_shadekinShadow, Transform(attached).Coordinates);
        RemComp(attached, nullspacecomp);

        if (TryComp<PullableComponent>(attached, out var pullable) && pullable.BeingPulled)
            _pulling.TryStopPull(attached, pullable);
    }

    public void OnStartup(EntityUid uid, NullSpaceComponent component, ComponentInit args)
    {
        // Hide from realspace eyes, keep the nullspace layer for the phased ent themselves.
        var visibility = EnsureComp<VisibilityComponent>(uid);
        _visibilitySystem.RemoveLayer((uid, visibility), (ushort)VisibilityFlags.Normal, false);
        _visibilitySystem.AddLayer((uid, visibility), (ushort)VisibilityFlags.NullSpace, false);
        _visibilitySystem.RefreshVisibility((uid, visibility));

        if (TryComp<EyeComponent>(uid, out var eye))
            _eye.SetVisibilityMask(uid, eye.VisibilityMask | (int)VisibilityFlags.NullSpace, eye);

        // Preserve pre-existing stealth from other sources: only add the shimmer
        // for entities that had none, and never remove someone else's stealth on unphase.
        component.HadStealth = TryComp<StealthComponent>(uid, out _);
        var stealth = EnsureComp<StealthComponent>(uid);
        if (!component.HadStealth)
            _stealth.SetVisibility(uid, 0.8f, stealth);

        SuppressFactions(uid, component, true);

        RemComp<KnockedDownComponent>(uid);

        EnsureComp<PressureImmunityComponent>(uid);
        EnsureComp<FTLSmashImmuneComponent>(uid);

        if (TryComp<GravityAffectedComponent>(uid, out var grav))
            _gravity.RefreshWeightless((uid, grav), false);

        if (TryComp<HandsComponent>(uid, out var handsComponent))
        {
            foreach (var hand in _hands.EnumerateHands((uid, handsComponent)))
            {
                if (_hands.GetHeldItem((uid, handsComponent), hand) is { } item)
                {
                    if (HasComp<UnremoveableComponent>(item))
                        continue;

                    if (TryComp<VirtualItemComponent>(item, out var vcomp))
                        if (HasComp<NullSpacePulledComponent>(vcomp.BlockingEntity) && TryComp<PullableComponent>(vcomp.BlockingEntity, out var pulling) && pulling.BeingPulled)
                        {
                            RemComp<NullSpacePulledComponent>(vcomp.BlockingEntity);
                            // Safety check so you can't pull something out of nullspace by phasing in.
                            if (!HasComp<NullSpaceComponent>(vcomp.BlockingEntity))
                                _phaseSystem.Phase(vcomp.BlockingEntity);
                            continue;
                        }

                    _hands.DoDrop((uid, handsComponent), hand, true);
                }

                if (_virtualItem.TrySpawnVirtualItemInHand(uid, uid, out var virtItem))
                    EnsureComp<UnremoveableComponent>(virtItem.Value);
            }
        }

        if (TryComp<PullableComponent>(uid, out var pullable2) && pullable2.BeingPulled)
        {
            // If the thing pulling you is in nullspace, you come along with them.
            if (pullable2.Puller is not { } puller || !HasComp<NullSpaceComponent>(puller))
                _pulling.TryStopPull(uid, pullable2);
        }

        // Inferus - the visibility system culls the phased entity from other clients' views, so they
        // never see its component events; relay the effect through a network event instead.
        RelayPhaseEffect(uid);
    }

    public void OnShutdown(EntityUid uid, NullSpaceComponent component, ComponentShutdown args)
    {
        if (TryComp<VisibilityComponent>(uid, out var visibility))
        {
            _visibilitySystem.AddLayer((uid, visibility), (ushort)VisibilityFlags.Normal, false);
            _visibilitySystem.RemoveLayer((uid, visibility), (ushort)VisibilityFlags.NullSpace, false);
            _visibilitySystem.RefreshVisibility((uid, visibility));
        }

        if (TryComp<EyeComponent>(uid, out var eye))
            _eye.SetVisibilityMask(uid, (int)VisibilityFlags.Normal, eye);

        SuppressFactions(uid, component, false);

        if (!component.HadStealth)
            RemComp<StealthComponent>(uid);
        RemComp<PressureImmunityComponent>(uid);
        RemComp<FTLSmashImmuneComponent>(uid);

        _virtualItem.DeleteInHandsMatching(uid, uid);

        // Inferus - see OnStartup; observers never see the unphase component event either.
        RelayPhaseEffect(uid);
    }

    /// <summary>
    /// Relays the phase effect to clients watching the position. Phased entities are culled from
    /// those clients by the visibility system, so they cannot play the effect from component events.
    /// </summary>
    private void RelayPhaseEffect(EntityUid uid)
    {
        var xform = Transform(uid);
        EntProtoId? prototype = null;
        if (TryComp(uid, typeof(MetaDataComponent), out var metaData) && metaData is MetaDataComponent meta && meta.EntityPrototype is { } proto)
            prototype = new EntProtoId(proto.ID);

        RaiseNetworkEvent(new NullSpacePhaseEffectEvent(
            GetNetEntity(uid),
            prototype,
            GetNetEntity(xform.Coordinates.EntityId),
            xform.Coordinates.Position,
            xform.WorldPosition,
            (float)xform.LocalRotation.Theta),
            Filter.Pvs(xform.Coordinates, entityMan: EntityManager));
    }

    public void OnRemove(EntityUid uid, NullSpaceComponent component, ComponentRemove args)
    {
        if (TryComp<GravityAffectedComponent>(uid, out var grav))
            _gravity.RefreshWeightless((uid, grav));
    }

    private void OnVirtualItemDeleted(EntityUid uid, NullSpaceComponent component, VirtualItemDeletedEvent args)
    {
        if (!TryComp<HandsComponent>(uid, out var handsComponent))
            return;

        foreach (var hand in _hands.EnumerateHands((uid, handsComponent)))
        {
            if (_hands.GetHeldItem((uid, handsComponent), hand) is { } item)
            {
                if (HasComp<UnremoveableComponent>(item))
                    continue;

                if (TryComp<VirtualItemComponent>(item, out var vcomp))
                {
                    // Safety check so you can't pull something into nullspace by phasing out.
                    if (HasComp<NullSpaceComponent>(vcomp.BlockingEntity))
                        _phaseSystem.Phase(vcomp.BlockingEntity);
                    continue;
                }

                _hands.DoDrop((uid, handsComponent), hand, true);
            }

            if (_virtualItem.TrySpawnVirtualItemInHand(uid, uid, out var virtItem))
                EnsureComp<UnremoveableComponent>(virtItem.Value);
        }
    }

    private void NullSpaceShunt(EntityUid uid, NullSpaceComponent component, NullSpaceShuntEvent args)
    {
        SpawnAtPosition(_shadekinShadow, Transform(uid).Coordinates);
        RemComp(uid, component);
    }

    public void SuppressFactions(EntityUid uid, NullSpaceComponent component, bool set)
    {
        if (set)
        {
            if (!TryComp<NpcFactionMemberComponent>(uid, out var factions))
                return;

            component.SuppressedFactions = factions.Factions.ToList();

            foreach (var faction in factions.Factions)
                _factions.RemoveFaction((uid, factions), faction);
        }
        else
        {
            foreach (var faction in component.SuppressedFactions)
                _factions.AddFaction(uid, faction);

            component.SuppressedFactions.Clear();
        }
    }

    private void OnExpose(EntityUid uid, NullSpaceComponent component, ref AtmosExposedGetAirEvent args)
    {
        if (args.Handled)
            return;

        // Nullspace ents breathe nothing.
        args.Gas = null;
        args.Handled = true;
    }
}
