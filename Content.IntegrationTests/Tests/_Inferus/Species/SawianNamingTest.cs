using System.Text.RegularExpressions;
using Content.Shared.Humanoid;
using Robust.Shared.Enums;

namespace Content.IntegrationTests.Tests._Inferus.Species;

/// <summary>
/// Checks sawians get designation names like #54125-"Rook".
/// </summary>
[TestFixture]
public sealed class SawianNamingTest
{
    private static readonly Regex Designation = new(@"^#\d{5}-""[A-Z][A-Za-z]+""$");

    [Test]
    public async Task SawiansGetDesignationNames([Values("Experiment", "Milky", "Dune")] string species)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var naming = server.EntMan.System<NamingSystem>();

        await server.WaitAssertion(() =>
        {
            for (var i = 0; i < 20; i++)
            {
                var name = naming.GetName(species, Gender.Female);
                Assert.That(Designation.IsMatch(name), Is.True, $"{name} is not a sawian designation name");
            }
        });

        await pair.CleanReturnAsync();
    }
}
