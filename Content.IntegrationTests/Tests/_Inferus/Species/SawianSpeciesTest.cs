using System.Collections.Generic;
using Content.Shared.Body;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Humanoid.Prototypes;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Inferus.Species;

/// <summary>
/// Checks the sawian species and the markings group whitelist aliases they rely on.
/// </summary>
[TestFixture]
public sealed class SawianSpeciesTest
{
    private static readonly (ProtoId<MarkingsGroupPrototype> Group, ProtoId<MarkingsGroupPrototype> Alias, ProtoId<MarkingPrototype> Own, ProtoId<MarkingPrototype> Foreign)[] Cases =
    [
        ("Experiment", "Vulpkanin", "VulpThreeSpurs", "LizardSnoutRoundNoggin"),
        ("Milky", "Vulpkanin", "VulpWedgeHeadRounder", "LizardTailKrillion"),
        ("Dune", "Reptilian", "LizardSnoutRoundNoggin", "VulpWedgeHead"),
    ];

    [Test]
    public async Task SawianGroupsInheritBaseSpeciesMarkings()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var protoMan = server.ProtoMan;
        var markingManager = server.ResolveDependency<MarkingManager>();

        await server.WaitAssertion(() =>
        {
            using (Assert.EnterMultipleScope())
            {
                foreach (var (group, alias, own, foreign) in Cases)
                {
                    Assert.That(markingManager.CanBeApplied(group, Sex.Male, protoMan.Index(own)), Is.True, $"{own} should be allowed on {group}");
                    Assert.That(markingManager.CanBeApplied(group, Sex.Male, protoMan.Index(foreign)), Is.False, $"{foreign} should not be allowed on {group}");
                    Assert.That(markingManager.CanBeApplied(alias, Sex.Male, protoMan.Index(own)), Is.False, $"{own} should stay sawian-only, but {alias} can use it");

                    foreach (var marking in protoMan.EnumeratePrototypes<MarkingPrototype>())
                    {
                        if (marking.GroupWhitelist == null || !marking.GroupWhitelist.Contains(alias))
                            continue;

                        foreach (var sex in new[] { Sex.Male, Sex.Female })
                        {
                            if (!markingManager.CanBeApplied(alias, sex, marking))
                                continue;

                            Assert.That(markingManager.CanBeApplied(group, sex, marking), Is.True, $"{marking.ID} is allowed on {alias} but not on its alias {group}");
                        }
                    }
                }
            }
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task SawianSpeciesSpawnWithSawianMarkingGroups()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;

        await server.WaitAssertion(() =>
        {
            foreach (var species in new[] { "Experiment", "Milky", "Dune" })
            {
                var proto = server.ProtoMan.Index<SpeciesPrototype>(species);
                var mob = entMan.Spawn(proto.Prototype, MapCoordinates.Nullspace);

                Assert.That(entMan.GetComponent<HumanoidProfileComponent>(mob).Species, Is.EqualTo(new ProtoId<SpeciesPrototype>(species)));

                var groups = new List<ProtoId<MarkingsGroupPrototype>>();
                var query = entMan.EntityQueryEnumerator<VisualOrganMarkingsComponent, OrganComponent>();
                while (query.MoveNext(out _, out var markings, out var organ))
                {
                    if (organ.Body == mob)
                        groups.Add(markings.MarkingData.Group);
                }

                Assert.That(groups, Is.Not.Empty, $"{species} has no marking organs");
                Assert.That(groups, Has.All.EqualTo(new ProtoId<MarkingsGroupPrototype>(species)), $"{species} has organs using another markings group");

                entMan.DeleteEntity(mob);
            }
        });

        await pair.CleanReturnAsync();
    }
}
