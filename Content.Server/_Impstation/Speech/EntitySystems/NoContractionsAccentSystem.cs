using System.Text.RegularExpressions;
using Content.Server._Impstation.Speech.Components;
using Content.Shared.Speech.EntitySystems; // Inferus - ReplacementAccentSystem lives in Content.Shared here
using Content.Shared.Speech;

namespace Content.Server._Impstation.Speech.EntitySystems;

public sealed partial class NoContractionsAccentComponentAccentSystem : EntitySystem
{
    [Dependency] private ReplacementAccentSystem _replacement = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<NoContractionsAccentComponent, AccentGetEvent>(OnAccent);
    }


    private void OnAccent(Entity<NoContractionsAccentComponent> entity, ref AccentGetEvent args)
    {
        args.Message = _replacement.ApplyReplacements(args.Message, "nocontractions");
    }
}
