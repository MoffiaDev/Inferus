using System.Linq;
using Content.Server._CD.Traits;
using Content.Server._Inferus.Sawians.Chip;
using Content.Shared._Inferus.Sawians.Chip;
using Content.Shared._Shitmed.Surgery.Wounds.Components;
using Content.Shared.Body;
using Content.Shared.Implants;
using Content.Shared.Implants.Components;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Inferus.Species;

/// <summary>
/// Checks the sawian control chip, what it gives its host, ion storm disruption, and detonation
/// </summary>
[TestFixture]
public sealed class SawianChipTest
{
    private const string Mob = "MobExperiment";
    private const string Chip = "SawianChipImplant";

    [Test]
    public async Task ChipGivesComponentsAndDisrupts()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var implants = entMan.System<SharedSubdermalImplantSystem>();
            var chips = entMan.System<SawianChipSystem>();

            var mob = entMan.SpawnEntity(Mob, map.GridCoords);
            Assert.That(implants.AddImplant(mob, Chip), Is.Not.Null);

            Assert.That(entMan.TryGetComponent<ChippedComponent>(mob, out var chipped), Is.True, "Chip should add ChippedComponent");
            Assert.That(entMan.HasComponent<SynthComponent>(mob), Is.True, "Chip should add SynthComponent");
            Assert.That(chips.IsFunctional(mob), Is.True);

            chips.Disrupt((mob, chipped!));
            Assert.That(chips.IsFunctional(mob), Is.False, "An ion storm should knock the chip offline");

            // an offline chip can't be armed
            chipped!.DetonationChance = 1f;
            Assert.That(chips.TryArm((mob, chipped), "test"), Is.False);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DetonationRemovesHead()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var map = await pair.CreateTestMap();
        EntityUid mob = default;

        await server.WaitAssertion(() =>
        {
            var implants = entMan.System<SharedSubdermalImplantSystem>();
            var chips = entMan.System<SawianChipSystem>();
            var body = entMan.System<BodySystem>();

            mob = entMan.SpawnEntity(Mob, map.GridCoords);
            implants.AddImplant(mob, Chip);
            var chipped = entMan.GetComponent<ChippedComponent>(mob);

            Assert.That(HasHead(body, mob), Is.True, "Mob should start with a head");
            chips.Detonate((mob, chipped));
            Assert.That(HasHead(body, mob), Is.False, "Detonation should take the head off");
        });

        await server.WaitRunTicks(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.HasComponent<ChippedComponent>(mob), Is.False, "A spent chip should be removed");
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task RemovalAttemptArmsChip()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var implants = entMan.System<SharedSubdermalImplantSystem>();
            var implanters = entMan.System<SharedImplanterSystem>();

            var mob = entMan.SpawnEntity(Mob, map.GridCoords);
            var user = entMan.SpawnEntity(Mob, map.GridCoords);
            var chip = implants.AddImplant(mob, Chip);
            Assert.That(chip, Is.Not.Null);

            var implanter = entMan.SpawnEntity("Implanter", map.GridCoords);
            var implanterComp = entMan.GetComponent<ImplanterComponent>(implanter);
            implanterComp.DeimplantChosen = Chip;
            implanters.Draw((implanter, implanterComp), user, mob);

            var chipped = entMan.GetComponent<ChippedComponent>(mob);
            Assert.That(chipped.DetonateAt, Is.Not.Null, "Trying to draw the chip should arm it");
            Assert.That(entMan.GetComponent<TransformComponent>(chip!.Value).ParentUid, Is.EqualTo(mob), "The chip should stay in its host");
        });

        await pair.CleanReturnAsync();
    }

    private static bool HasHead(BodySystem body, EntityUid mob)
    {
        return body.EnumerateOrgans<WoundableComponent>(mob).Any(o => o.Comp1.Category == "Head");
    }
}
