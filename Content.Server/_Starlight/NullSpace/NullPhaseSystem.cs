// Ported from Starlight (Keer-Sar/Starlight), adapted to Inferus.
using System.Linq;
using Content.Server.Ghost;
using Content.Shared._Starlight;
using Content.Shared._Starlight.NullSpace;
using Content.Shared.Actions;
using Content.Shared.Clothing.Components;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Light.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.NullSpace;

/// <summary>
/// Handles the shadekin NullPhase action so it toggles the user in and out of nullspace.
/// </summary>
public sealed partial class NullSpacePhaseSystem : EntitySystem
{
    [Dependency] private SharedActionsSystem _actionsSystem = default!;
    [Dependency] private PhysicsSystem _physics = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private GhostSystem _ghost = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private InventorySystem _inventorySystem = default!;

    private readonly EntProtoId _shadekinShadow = "ShadekinShadow";
    private readonly EntProtoId _shadekinPhaseInEffect = "ShadekinPhaseInEffect";
    private readonly EntProtoId _shadekinPhaseOutEffect = "ShadekinPhaseOutEffect";

    public override void Initialize()
    {
        base.Initialize();
        // ComponentInit, not MapInit: the component is added at runtime by the phase trait or clothing.
        SubscribeLocalEvent<NullPhaseComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<NullPhaseComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<NullPhaseComponent, GotEquippedEvent>(OnEquipped);
        SubscribeLocalEvent<NullPhaseComponent, GotUnequippedEvent>(OnUnequipped);
        SubscribeLocalEvent<NullPhaseComponent, NullPhaseActionEvent>(OnPhaseAction);
    }

    private void OnInit(EntityUid uid, NullPhaseComponent component, ComponentInit args)
    {
        Toggle(uid, component, true);
    }

    public void OnShutdown(EntityUid uid, NullPhaseComponent component, ComponentShutdown args)
    {
        Toggle(uid, component, false);
    }

    private void OnEquipped(EntityUid uid, NullPhaseComponent component, GotEquippedEvent args)
    {
        if (!TryComp<ClothingComponent>(uid, out var clothing)
            || !clothing.Slots.HasFlag(args.SlotFlags))
            return;

        EnsureComp<NullPhaseComponent>(args.EquipTarget);
        if (!component.PreventLightFlicker
            || !TryComp<ShadekinComponent>(args.EquipTarget, out var shadekin))
            return;
        component.OriginalFlickerFlagState = shadekin.DoLightFlicker;
        shadekin.DoLightFlicker = false;
    }

    private void OnUnequipped(EntityUid uid, NullPhaseComponent component, GotUnequippedEvent args)
    {
        RemComp<NullPhaseComponent>(args.EquipTarget);
        if (!component.PreventLightFlicker
            || !TryComp<ShadekinComponent>(args.EquipTarget, out var shadekin))
            return;
        shadekin.DoLightFlicker = component.OriginalFlickerFlagState;
    }

    private void OnPhaseAction(EntityUid uid, NullPhaseComponent component, NullPhaseActionEvent args)
    {
        if (CanPhase(uid))
            Phase(uid);

        args.Handled = true;
    }

    private void Toggle(EntityUid uid, NullPhaseComponent component, bool toggle)
    {
        if (toggle)
            _actionsSystem.AddAction(uid, ref component.PhaseAction, component.PhaseActionPrototype, uid);
        else
            _actionsSystem.RemoveAction(uid, component.PhaseAction);
    }

    public bool CanPhase(EntityUid uid)
    {
        if (TryComp<NullSpaceComponent>(uid, out _))
        {
            // Phasing back in: can't materialise inside something solid.
            if (_physics.GetEntitiesIntersectingBody(uid, (int)CollisionGroup.Impassable).Count > 0)
            {
                _popup.PopupEntity(Loc.GetString("revenant-in-solid"), uid, uid);
                return false;
            }
        }
        else
        {
            // No phasing if you're in a container.
            if (_container.IsEntityInContainer(uid))
            {
                _popup.PopupEntity(Loc.GetString("nullspace-phase-fail"), uid, uid);
                return false;
            }

            // No phasing if you're blocked by a nullspace blocker.
            foreach (var entity in _lookup.GetEntitiesIntersecting(Transform(uid).Coordinates))
            {
                if (HasComp<NullSpaceBlockerComponent>(entity))
                {
                    _popup.PopupEntity(Loc.GetString("nullspace-phase-fail"), uid, uid);
                    return false;
                }
            }

            // No phasing if you're holding or have (even in a backpack) something that counts as a mob.
            if (TryComp<InventoryComponent>(uid, out var inventoryComponent) && _inventorySystem.TryGetSlots(uid, out var slots))
                foreach (var slot in slots)
                    if (_inventorySystem.TryGetSlotEntity(uid, slot.Name, out var slotEnt, inventoryComponent))
                    {
                        if (HasComp<MobStateComponent>(slotEnt))
                        {
                            _popup.PopupEntity(Loc.GetString("nullspace-phase-fail"), uid, uid);
                            return false;
                        }

                        if (TryComp<ContainerManagerComponent>(slotEnt, out var containercomp))
                            foreach (var container in containercomp.Containers.Values)
                                foreach (var contEnt in container.ContainedEntities)
                                    if (HasComp<MobStateComponent>(contEnt))
                                    {
                                        _popup.PopupEntity(Loc.GetString("nullspace-phase-fail"), uid, uid);
                                        return false;
                                    }
                    }
        }

        return true;
    }

    public void Phase(EntityUid uid)
    {
        if (TryComp<NullSpaceComponent>(uid, out _))
        {
            // Phase back into realspace.
            if (TryComp<ShadekinComponent>(uid, out var shadekin) && shadekin.DoLightFlicker)
                FlickerNearbyLights(uid);

            var effect = SpawnAtPosition(_shadekinPhaseInEffect, Transform(uid).Coordinates);
            Transform(effect).LocalRotation = Transform(uid).LocalRotation;

            RemComp<NullSpaceComponent>(uid);
        }
        else
        {
            // Phase out of realspace.
            EnsureComp<NullSpaceComponent>(uid);

            if (TryComp<ShadekinComponent>(uid, out var shadekin) && shadekin.DoLightFlicker)
                FlickerNearbyLights(uid);

            var effect = SpawnAtPosition(_shadekinPhaseOutEffect, Transform(uid).Coordinates);
            Transform(effect).LocalRotation = Transform(uid).LocalRotation;
        }
    }

    /// <summary>
    /// Starlight: shadekins flicker the lights around them when they phase.
    /// </summary>
    private void FlickerNearbyLights(EntityUid uid)
    {
        var lightQuery = _lookup.GetEntitiesInRange(uid, 5, flags: LookupFlags.StaticSundries)
            .Where(x => HasComp<PoweredLightComponent>(x));
        foreach (var light in lightQuery)
            _ghost.DoGhostBooEvent(light);
    }
}
