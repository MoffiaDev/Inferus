#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using Content.Client._EE.Overlays.Switchable;
using Content.Client.Overlays;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Pair;
using Content.Shared._EE.Overlays.Switchable;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Body;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Inventory;
using Content.Shared.Mind;
using Content.Shared.Toggleable;
using Content.Shared.Wagging;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Server.GameObjects;
using Robust.Server.Player;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.UnitTesting;
using SharedNightVisionComponent = Content.Shared.Overlays.NightVisionComponent;
using SharedNightVisionSystem = Content.Shared.NightVision.SharedNightVisionSystem;

namespace Content.IntegrationTests.Tests.Mobs;

[TestFixture]
public sealed class AsakimGearTest : GameTest
{
    public override PoolSettings PoolSettings => new()
    {
        DummyTicker = false,
        Connected = true,
        Dirty = true
    };

    [Test]
    public async Task AsakimGearVisionsAndDisplacement()
    {
        await Pair.CreateTestMap();
        var mapPos = Pair.TestMap!.GridCoords.Offset(new Vector2(2.5f, 2.5f));

        EntityUid mob = default;
        var session = Pair.Client.Session!;

        await Pair.Server.WaitPost(() =>
        {
            var playerMan = Pair.Server.ResolveDependency<IPlayerManager>();
            var serverSession = playerMan.GetSessionById(session.UserId);
            var entMan = Pair.Server.ResolveDependency<IEntityManager>();
            mob = entMan.SpawnEntity("MobAsakim", mapPos);
            var mindSys = entMan.System<Server.Mind.MindSystem>();
            var mind = mindSys.CreateMind(session.UserId, "ProbeAsakim");
            mindSys.TransferTo(mind, mob, ghostCheckOverride: true, mind: mind.Comp);
            playerMan.SetAttachedEntity(serverSession, mob);
        });

        await Pair.RunTicksSync(10);

        // Equip the jumpsuit + hardsuit helmet server-side.
        await Pair.Server.WaitPost(() =>
        {
            var entMan = Pair.Server.ResolveDependency<IEntityManager>();
            var jumpsuit = entMan.SpawnEntity("ClothingUniformJumpsuitAsakim", mapPos);
            var helmet = entMan.SpawnEntity("ClothingHelmetHardsuitAsakim", mapPos);
            var inv = entMan.System<InventorySystem>();
            Assert.That(inv.TryEquip(mob, jumpsuit, "jumpsuit", force: true), Is.True, "jumpsuit equip failed");
            Assert.That(inv.TryEquip(mob, helmet, "head", force: true), Is.True, "helmet equip failed");
        });

        await Pair.RunTicksSync(15);

        // Server-side component sanity.
        await Pair.Server.WaitPost(() =>
        {
            var entMan = Pair.Server.ResolveDependency<IEntityManager>();
            Assert.Multiple(() =>
            {
                Assert.That(entMan.TryGetComponent(mob, out SharedNightVisionComponent? nv), Is.True, "mob has no NightVision");
                Assert.That(nv!.Enabled, Is.False, "NV should start disabled");
                Assert.That(nv.Action, Is.Not.Null, "NV has no toggle action");

                Assert.That(entMan.TryGetComponent(mob, out InventoryComponent? invComp), Is.True);
                Assert.That(invComp!.SpeciesId, Is.EqualTo("asakim"));
                Assert.That(invComp.Displacements.Keys, Contains.Item("jumpsuit"));
                Assert.That(invComp.Displacements.Keys, Contains.Item("shoes"));
            });
        });

        // Client-side: the equipped jumpsuit should have gained a displacement layer.
        await Pair.Client.WaitPost(() =>
        {
            var clientEntMan = Pair.Client.ResolveDependency<IEntityManager>();
            var clientMob = ToClientUid(mob);
            Assert.That(clientEntMan.EntityExists(clientMob), Is.True, "client does not have the mob");

            var sprite = clientEntMan.GetComponent<SpriteComponent>(clientMob);
            Assert.Multiple(() =>
            {
                Assert.That(sprite.LayerMapTryGet("jumpsuit-0", out _, false), Is.True,
                    "no jumpsuit-0 layer on client");
                Assert.That(sprite.LayerMapTryGet("jumpsuit-0-displacement", out _, false), Is.True,
                    "no displacement layer on client");
            });
        });

        // NV toggle: server SetEnabled should network to the client.
        await Pair.Server.WaitPost(() =>
        {
            var entMan = Pair.Server.ResolveDependency<IEntityManager>();
            var nv = entMan.GetComponent<SharedNightVisionComponent>(mob);
            entMan.System<SharedNightVisionSystem>().SetEnabled((mob, nv), true);
        });

        await Pair.RunTicksSync(10);

        await Pair.Client.WaitPost(() =>
        {
            var clientEntMan = Pair.Client.ResolveDependency<IEntityManager>();
            var clientMob = ToClientUid(mob);
            Assert.That(clientEntMan.TryGetComponent(clientMob, out SharedNightVisionComponent? nv), Is.True);
            Assert.That(nv!.Enabled, Is.True, "NV Enabled did not network to client");
        });

        // Thermal: toggling the helmet's action should start the pulse (server-side state).
        await Pair.Server.WaitPost(() =>
        {
            var entMan = Pair.Server.ResolveDependency<IEntityManager>();
            var helmet = SlotEntity(entMan, mob, "head");
            Assert.That(helmet, Is.Not.Null, "helmet not found in head slot");
            Assert.That(entMan.TryGetComponent(helmet!.Value, out ThermalVisionComponent? tv), Is.True,
                "helmet has no ThermalVisionComponent");
            Assert.That(tv!.ToggleAction, Is.EqualTo("PulseThermalVision"));
            Assert.That(tv.PulseTime, Is.EqualTo(1f));

            entMan.EventBus.RaiseLocalEvent(helmet.Value, new ToggleThermalVisionEvent());
        });

        await Pair.RunTicksSync(2);

        await Pair.Server.WaitPost(() =>
        {
            var entMan = Pair.Server.ResolveDependency<IEntityManager>();
            var helmet = SlotEntity(entMan, mob, "head");
            var tv = entMan.GetComponent<ThermalVisionComponent>(helmet!.Value);
            Assert.That(tv.PulseAccumulator, Is.LessThan(tv.PulseTime),
                "thermal pulse did not start (accumulator at max)");
        });
    }

    /// <summary>
    /// Exercises the real button-press path: server-side action perform for the NV toggle and the
    /// thermal pulse, plus the client-side predicted raise that drives thermal rendering.
    /// </summary>
    [Test]
    public async Task AsakimActionPressPaths()
    {
        await Pair.CreateTestMap();
        var mapPos = Pair.TestMap!.GridCoords.Offset(new Vector2(2.5f, 2.5f));

        EntityUid mob = default;
        var session = Pair.Client.Session!;

        await Pair.Server.WaitPost(() =>
        {
            var playerMan = Pair.Server.ResolveDependency<IPlayerManager>();
            var serverSession = playerMan.GetSessionById(session.UserId);
            var entMan = Pair.Server.ResolveDependency<IEntityManager>();
            mob = entMan.SpawnEntity("MobAsakim", mapPos);
            var mindSys = entMan.System<Server.Mind.MindSystem>();
            var mind = mindSys.CreateMind(session.UserId, "ProbeAsakimPress");
            mindSys.TransferTo(mind, mob, ghostCheckOverride: true, mind: mind.Comp);
            playerMan.SetAttachedEntity(serverSession, mob);
        });

        await Pair.RunTicksSync(10);

        await Pair.Server.WaitPost(() =>
        {
            var entMan = Pair.Server.ResolveDependency<IEntityManager>();
            var helmet = entMan.SpawnEntity("ClothingHelmetHardsuitAsakim", mapPos);
            var inv = entMan.System<InventorySystem>();
            Assert.That(inv.TryEquip(mob, helmet, "head", force: true), Is.True, "helmet equip failed");
        });

        await Pair.RunTicksSync(15);

        // Diagnostic: which ToggleNightVisionEvent does the granted NV action resolve to?
        // Two classes share that name (upstream + _EE); YAML !type: resolution picks one for both.
        await Pair.Server.WaitPost(() =>
        {
            var entMan = Pair.Server.ResolveDependency<IEntityManager>();
            Assert.That(entMan.TryGetComponent(mob, out SharedNightVisionComponent? nv), Is.True);
            Assert.That(nv!.ActionEntity, Is.Not.Null, "NV toggle action was never granted");
            var instant = entMan.GetComponent<InstantActionComponent>(nv.ActionEntity!.Value);
            // Event is [Access]-restricted to SharedActionsSystem; read it via reflection for the diagnostic.
            var eventField = typeof(InstantActionComponent).GetField("Event");
            var evt = eventField?.GetValue(instant);
            Assert.That(evt, Is.Not.Null, "NV action has no event");
            Assert.That(evt!.GetType().FullName,
                Is.EqualTo("Content.Shared.Overlays.ToggleNightVisionEvent"),
                $"ActionToggleNightVision resolved to {evt.GetType().FullName}");
        });

        // Press NV through the server perform path (what the action button ultimately runs).
        await Pair.Server.WaitPost(() =>
        {
            var entMan = Pair.Server.ResolveDependency<IEntityManager>();
            var nv = entMan.GetComponent<SharedNightVisionComponent>(mob);
            var actionEnt = nv.ActionEntity!.Value;
            var actions = entMan.System<SharedActionsSystem>();
            actions.PerformAction((mob, entMan.GetComponent<ActionsComponent>(mob)),
                (actionEnt, entMan.GetComponent<ActionComponent>(actionEnt)));
        });

        await Pair.RunTicksSync(10);

        await Pair.Client.WaitPost(() =>
        {
            var clientEntMan = Pair.Client.ResolveDependency<IEntityManager>();
            var clientMob = ToClientUid(mob);
            Assert.That(clientEntMan.TryGetComponent(clientMob, out SharedNightVisionComponent? nv), Is.True);
            Assert.That(nv!.Enabled, Is.True, "NV did not enable after the action was pressed");

            var overlayMan = Pair.Client.ResolveDependency<IOverlayManager>();
            Assert.That(overlayMan.HasOverlay<NightVisionOverlay>(), Is.True, "NV overlay was not added on client");
        });

        // Thermal: press through the server perform path.
        EntityUid helmet = default;
        await Pair.Server.WaitPost(() =>
        {
            var entMan = Pair.Server.ResolveDependency<IEntityManager>();
            helmet = SlotEntity(entMan, mob, "head")!.Value;
            var tv = entMan.GetComponent<ThermalVisionComponent>(helmet);
            Assert.That(tv.ToggleActionEntity, Is.Not.Null, "thermal action was not granted via equipment");
            var actionEnt = tv.ToggleActionEntity!.Value;
            var actions = entMan.System<SharedActionsSystem>();
            actions.PerformAction((mob, entMan.GetComponent<ActionsComponent>(mob)),
                (actionEnt, entMan.GetComponent<ActionComponent>(actionEnt)));
        });

        await Pair.RunTicksSync(2);

        await Pair.Server.WaitPost(() =>
        {
            var entMan = Pair.Server.ResolveDependency<IEntityManager>();
            var tv = entMan.GetComponent<ThermalVisionComponent>(helmet);
            Assert.That(tv.PulseAccumulator, Is.LessThan(tv.PulseTime), "server thermal pulse did not start");
        });

        // What the client's predicted action execution does: raise the event locally on the helmet.
        await Pair.Client.WaitPost(() =>
        {
            var clientEntMan = Pair.Client.ResolveDependency<IEntityManager>();
            var clientHelmet = ToClientUid(helmet);
            clientEntMan.EventBus.RaiseLocalEvent(clientHelmet, new ToggleThermalVisionEvent());
        });

        await Pair.RunTicksSync(2);

        await Pair.Client.WaitPost(() =>
        {
            var clientEntMan = Pair.Client.ResolveDependency<IEntityManager>();
            var clientHelmet = ToClientUid(helmet);
            Assert.That(clientEntMan.TryGetComponent(clientHelmet, out ThermalVisionComponent? tv), Is.True,
                "client does not have the helmet");
            Assert.That(tv!.PulseAccumulator, Is.LessThan(tv.PulseTime), "client thermal pulse did not simulate");

            var overlayMan = Pair.Client.ResolveDependency<IOverlayManager>();
            Assert.That(overlayMan.HasOverlay<ThermalVisionOverlay>(), Is.True, "thermal overlay was not added on client");
        });
    }

    /// <summary>
    /// The wagging action must only exist while the mob's tail markings have an animated variant.
    /// Freshly spawned Asakim get a default LizardTailSmooth (which has LizardTailSmoothAnimated),
    /// so the action starts granted; switching to a marking without an animated variant must hide it.
    /// </summary>
    [Test]
    public async Task AsakimWaggingActionGating()
    {
        await Pair.CreateTestMap();
        var mapPos = Pair.TestMap!.GridCoords.Offset(new Vector2(2.5f, 2.5f));

        EntityUid mob = default;

        await Pair.Server.WaitPost(() =>
        {
            var entMan = Pair.Server.ResolveDependency<IEntityManager>();
            mob = entMan.SpawnEntity("MobAsakim", mapPos);
        });

        await Pair.RunTicksSync(10);

        await Pair.Server.WaitPost(() =>
        {
            var entMan = Pair.Server.ResolveDependency<IEntityManager>();
            Assert.Multiple(() =>
            {
                Assert.That(entMan.TryGetComponent(mob, out WaggingComponent? wag), Is.True, "mob has no Wagging");
                Assert.That(entMan.HasComponent<BodyComponent>(mob), Is.True, "mob has no body");
                // Default spawn markings include LizardTailSmooth, which has an animated variant.
                Assert.That(wag!.ActionEntity, Is.Not.Null, "wagging action not granted for the default animated tail");
            });
        });

        // LizardTailGirdled has no LizardTailGirdledAnimated variant: the action must disappear.
        await Pair.Server.WaitPost(() =>
        {
            var entMan = Pair.Server.ResolveDependency<IEntityManager>();
            entMan.System<SharedVisualBodySystem>().ApplyMarkings(mob, new()
            {
                [new ProtoId<OrganCategoryPrototype>("Torso")] = new()
                {
                    [HumanoidVisualLayers.Tail] = new()
                    {
                        new Marking { MarkingId = "LizardTailGirdled" }
                    }
                }
            });
        });

        await Pair.RunTicksSync(2);

        await Pair.Server.WaitPost(() =>
        {
            var entMan = Pair.Server.ResolveDependency<IEntityManager>();
            var wag = entMan.GetComponent<WaggingComponent>(mob);
            Assert.That(wag.ActionEntity, Is.Null, "wagging action persisted for a tail marking without an animated variant");
        });

        // Switching back to an animated tail must re-grant the action.
        await Pair.Server.WaitPost(() =>
        {
            var entMan = Pair.Server.ResolveDependency<IEntityManager>();
            entMan.System<SharedVisualBodySystem>().ApplyMarkings(mob, new()
            {
                [new ProtoId<OrganCategoryPrototype>("Torso")] = new()
                {
                    [HumanoidVisualLayers.Tail] = new()
                    {
                        new Marking { MarkingId = "LizardTailSmooth" }
                    }
                }
            });
        });

        await Pair.RunTicksSync(2);

        await Pair.Server.WaitPost(() =>
        {
            var entMan = Pair.Server.ResolveDependency<IEntityManager>();
            var wag = entMan.GetComponent<WaggingComponent>(mob);
            Assert.That(wag.ActionEntity, Is.Not.Null, "wagging action not re-granted for a tail marking with an animated variant");
        });

        // Press the action (the button raises ToggleActionEvent on the mob). Enabling wagging swaps
        // the tail marking to its Animated variant, which fires ApplyOrganMarkingsEvent - the
        // regression: the re-check used to look for {Animated}Animated, find nothing, and remove the
        // toggle mid-wag so the player could never wag back off.
        await Pair.Server.WaitPost(() =>
        {
            var entMan = Pair.Server.ResolveDependency<IEntityManager>();
            entMan.EventBus.RaiseLocalEvent(mob, new ToggleActionEvent());
        });

        await Pair.RunTicksSync(2);

        await Pair.Server.WaitPost(() =>
        {
            var entMan = Pair.Server.ResolveDependency<IEntityManager>();
            var wag = entMan.GetComponent<WaggingComponent>(mob);
            Assert.Multiple(() =>
            {
                Assert.That(wag.Wagging, Is.True, "wagging did not enable");
                Assert.That(wag.ActionEntity, Is.Not.Null, "wagging toggle disappeared while wagging is enabled");
            });

            Assert.That(TailMarkingIds(entMan, mob), Contains.Item("LizardTailSmoothAnimated"),
                $"tail did not swap to the animated variant; got [{string.Join(",", TailMarkingIds(entMan, mob))}]");
        });

        // Toggling back off must restore the base marking and keep the action.
        await Pair.Server.WaitPost(() =>
        {
            var entMan = Pair.Server.ResolveDependency<IEntityManager>();
            entMan.EventBus.RaiseLocalEvent(mob, new ToggleActionEvent());
        });

        await Pair.RunTicksSync(2);

        await Pair.Server.WaitPost(() =>
        {
            var entMan = Pair.Server.ResolveDependency<IEntityManager>();
            var wag = entMan.GetComponent<WaggingComponent>(mob);
            Assert.Multiple(() =>
            {
                Assert.That(wag.Wagging, Is.False, "wagging did not disable");
                Assert.That(wag.ActionEntity, Is.Not.Null, "wagging toggle disappeared after disabling");
            });

            Assert.That(TailMarkingIds(entMan, mob), Contains.Item("LizardTailSmooth"),
                $"tail did not revert to the base marking; got [{string.Join(",", TailMarkingIds(entMan, mob))}]");
        });
    }

    private static List<string> TailMarkingIds(IEntityManager entMan, EntityUid mob)
    {
        if (!entMan.System<SharedVisualBodySystem>().TryGatherMarkingsData(mob,
                [HumanoidVisualLayers.Tail], out _, out _, out var applied))
            return new();

        if (applied == null || !applied.TryGetValue(new ProtoId<OrganCategoryPrototype>("Torso"), out var layers))
            return new();

        return layers.GetValueOrDefault(HumanoidVisualLayers.Tail)?.Select(m => m.MarkingId.Id).ToList() ?? new();
    }

    private static EntityUid? SlotEntity(IEntityManager entMan, EntityUid mob, string slot)
    {
        if (!entMan.TryGetComponent(mob, out ContainerManagerComponent? containers))
            return null;
        if (!containers.Containers.TryGetValue(slot, out var container))
            return null;
        return container.ContainedEntities.FirstOrDefault();
    }
}
