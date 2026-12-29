using Content.Shared.Examine;

namespace Content.Shared._Inferus.Economy;

/// <summary>
/// Tell players that an ATM takes spesos and credit cash when they examine it.
/// </summary>
public sealed partial class InferusEconomyExamineSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AtmComponent, ExaminedEvent>(OnAtmExamined);
    }

    private void OnAtmExamined(EntityUid uid, AtmComponent component, ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        args.PushMarkup(Loc.GetString("inferus-economy-atm-examine"));
    }
}