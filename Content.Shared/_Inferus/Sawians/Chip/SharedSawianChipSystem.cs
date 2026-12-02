using Content.Shared._Inferus.IdentityManagement;
using Content.Shared.Implants.Components;
using Content.Shared.Medical.HealthAnalyzer;
using Content.Shared.Mindshield.Components;
using Content.Shared.Popups;
using Robust.Shared.Timing;

namespace Content.Shared._Inferus.Sawians.Chip;

/// <summary>
/// Handles what a sawian control chip does for its owner, scanning their health, and hiding the identity of mindshielded people.
/// </summary>
public abstract partial class SharedSawianChipSystem : EntitySystem
{
    [Dependency] protected IGameTiming Timing = default!;
    [Dependency] protected SharedPopupSystem Popup = default!;
    [Dependency] private HealthAnalyzerSystem _analyzer = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SawianChipComponent, SawianChipScanActionEvent>(OnScanAction);
        SubscribeLocalEvent<ChippedComponent, ObscureIdentityEvent>(OnObscureIdentity);
    }

    /// <summary>
    /// Whether the chip is working, rather than knocked offline by an ion storm.
    /// </summary>
    public bool IsFunctional(Entity<ChippedComponent?> ent)
    {
        return Resolve(ent, ref ent.Comp, false) && Timing.CurTime >= ent.Comp.DisruptedUntil;
    }

    private void OnScanAction(Entity<SawianChipComponent> ent, ref SawianChipScanActionEvent args)
    {
        if (args.Handled)
            return;

        var user = args.Performer;
        if (!TryComp<SubdermalImplantComponent>(ent, out var implant) || implant.ImplantedEntity != user)
            return;

        args.Handled = true;

        if (!IsFunctional(user))
        {
            Popup.PopupClient(Loc.GetString("sawian-chip-offline"), user, user, PopupType.SmallCaution);
            return;
        }

        if (TryComp<HealthAnalyzerComponent>(ent, out var analyzer))
            _analyzer.StartScan((ent, analyzer), user, user);
    }

    private void OnObscureIdentity(Entity<ChippedComponent> ent, ref ObscureIdentityEvent args)
    {
        if (args.Name != null || !HasComp<MindShieldComponent>(args.Target) || !IsFunctional(ent.AsNullable()))
            return;

        args.Name = Loc.GetString(ent.Comp.ObscuredName);
    }
}
