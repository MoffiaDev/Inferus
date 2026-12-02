using System.Linq;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;

namespace Content.IntegrationTests.Tests._Inferus.Species;

/// <summary>
/// Checks that a species' default eye color and default markings end up on its default appearance.
/// </summary>
[TestFixture]
public sealed class SpeciesDefaultLookTest
{
    [Test]
    public async Task DefaultMarkingsSurviveValidation()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var protoMan = server.ProtoMan;

        await server.WaitAssertion(() =>
        {
            using (Assert.EnterMultipleScope())
            {
                foreach (var species in protoMan.EnumeratePrototypes<SpeciesPrototype>())
                {
                    if (!HumanoidCharacterAppearance.HasSpeciesDefaultLook(species))
                        continue;

                    foreach (var sex in species.Sexes)
                    {
                        var appearance = HumanoidCharacterAppearance.DefaultWithSpecies(species.ID, sex);

                        if (species.DefaultEyeColor is { } eyes)
                            Assert.That(appearance.EyeColor, Is.EqualTo(eyes), $"{species.ID} lost its default eye color");

                        var markings = appearance.Markings.Values.SelectMany(layers => layers.Values).SelectMany(list => list).ToList();
                        foreach (var entry in species.DefaultMarkings)
                        {
                            var index = markings.FindIndex(m => m.MarkingId == entry.Id);
                            Assert.That(index, Is.Not.Negative, $"{species.ID} ({sex}) lost its default marking {entry.Id}");
                            if (index < 0)
                                continue;

                            var marking = markings[index];

                            for (var i = 0; i < entry.Colors.Count; i++)
                            {
                                Assert.That(marking.MarkingColors[i], Is.EqualTo(entry.Colors[i]), $"{species.ID} default marking {entry.Id} layer {i} has the wrong color");
                            }
                        }
                    }
                }
            }
        });

        await pair.CleanReturnAsync();
    }
}
