using Content.Shared._Inferus.Examine;
using Content.Shared._Inferus.IdentityManagement;
using Content.Shared.Implants;
using Content.Shared.Implants.Components;
using Content.Shared.Medical.HealthAnalyzer;
using Content.Shared.Mindshield;
using Content.Shared.Mindshield.Components;
using Content.Shared.Popups;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Shared._Inferus.Sawians.Chip;

/// <summary>
/// Handles what a sawian control chip does for its owner, scanning their health, and hiding the identity of mindshielded people.
/// </summary>
public abstract partial class SharedSawianChipSystem : EntitySystem
{
    [Dependency] protected IGameTiming Timing = default!;
    [Dependency] protected SharedPopupSystem Popup = default!;
    [Dependency] private HealthAnalyzerSystem _analyzer = default!;
    [Dependency] private MindShieldSystem _mindShield = default!;
    [Dependency] private IComponentFactory _factory = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SawianChipComponent, SawianChipScanActionEvent>(OnScanAction);
        SubscribeLocalEvent<ChippedComponent, ObscureIdentityEvent>(OnObscureIdentity);
        SubscribeLocalEvent<ChippedComponent, ExamineObscuredEvent>(OnExamineObscured);
        SubscribeLocalEvent<ChippedComponent, AddImplantAttemptEvent>(OnAddImplantAttempt);
        SubscribeLocalEvent<MindShieldComponent, AddImplantAttemptEvent>(OnMindshieldedAddImplantAttempt);
    }

    /// <summary>
    /// Replaces the whole examine text of a mindshielded person while the chip is working
    /// </summary>
    private void OnExamineObscured(Entity<ChippedComponent> ent, ref ExamineObscuredEvent args)
    {
        if (args.Message != null || ent.Owner == args.Target || !IsObscured(args.Target) || !IsFunctional(ent.AsNullable()))
            return;

        args.Message = FormattedMessage.FromUnformatted(Loc.GetString("sawian-chip-examine-obscured"));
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

    /// <summary>
    /// Whether a chip can't make out this person
    /// </summary>
    public bool IsObscured(EntityUid target)
    {
        _mindShield.GetMindshieldStatus(target, out var isMindshielded, out _);
        return isMindshielded;
    }

    private void OnObscureIdentity(Entity<ChippedComponent> ent, ref ObscureIdentityEvent args)
    {
        if (args.Name != null || !IsObscured(args.Target) || !IsFunctional(ent.AsNullable()))
            return;

        args.Name = Loc.GetString(ent.Comp.ObscuredName);
    }

    /// <summary>
    /// A chipped sawian can't be mindshielded, whatever kind of mindshield implant it is. The user is told why.
    /// </summary>
    private void OnAddImplantAttempt(Entity<ChippedComponent> ent, ref AddImplantAttemptEvent args)
    {
        if (!GrantsMindshield(args.Implant))
            return;

        args.FailureMessage = "sawian-chip-rejects-mindshield";
        args.Cancel();
    }

    /// <summary>
    /// Someone who already holds a mindshield can't take the chip. The user is told why.
    /// </summary>
    private void OnMindshieldedAddImplantAttempt(Entity<MindShieldComponent> ent, ref AddImplantAttemptEvent args)
    {
        if (!HasComp<SawianChipComponent>(args.Implant))
            return;

        args.FailureMessage = "sawian-chip-blocked-by-mindshield";
        args.Cancel();
    }

    /// <summary>
    /// Whether an implant gives a mindshield, by being a mindshield implant or by adding the mindshield to its host.
    /// </summary>
    private bool GrantsMindshield(EntityUid implant)
    {
        if (HasComp<MindShieldImplantComponent>(implant))
            return true;

        return TryComp<SubdermalImplantComponent>(implant, out var comp)
            && comp.ImplantComponents.ContainsKey(_factory.GetComponentName<MindShieldComponent>());
    }
}
