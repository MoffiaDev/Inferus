using Content.Shared._Inferus.Speech.Accents;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests._Inferus.Species;

// we are duned

[TestFixture, TestOf(typeof(DuneAccentSystem))]
public sealed class DuneAccentTest
{
    [TestCase("I am hungry.", "Du-ne hun-gry...")]
    [TestCase("Hello, you are my friend!", "Hell-o... Fri-end is Du-ne fri-end!")]
    [TestCase("The gun scares me", "Boom-stick sca-res Du-ne...")]
    [TestCase("I don't know what you mean", "Du-ne not know what fri-end me-an...")]
    public async Task DuneSpeech(string input, string expected)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.EntMan;
        var accent = entMan.System<DuneAccentSystem>();

        await server.WaitAssertion(() =>
        {
            var mob = entMan.Spawn("MobDune", MapCoordinates.Nullspace);
            var comp = entMan.GetComponent<DuneAccentComponent>(mob);

            // Remove the randomness so the output is predictable.
            comp.HyphenChance = 1f;
            comp.PauseChance = 0f;
            comp.GrowlChance = 0f;
            comp.MurmurChance = 0f;

            Assert.That(accent.Accentuate(input, (mob, comp)), Is.EqualTo(expected));
            entMan.DeleteEntity(mob);
        });

        await pair.CleanReturnAsync();
    }
}
