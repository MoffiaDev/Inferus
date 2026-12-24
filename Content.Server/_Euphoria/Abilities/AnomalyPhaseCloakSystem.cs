using Content.Shared._Euphoria.Abilities;
using Content.Shared.Stealth;
using Content.Shared.Stealth.Components;

namespace Content.Server._Euphoria.Abilities;

/// <summary>
/// Toggles the anomaly's photonic phase: near-total invisibility with a shimmer,
/// the same effect a ninja's phase cloak suit gives, without needing the suit.
/// </summary>
public sealed partial class AnomalyPhaseCloakSystem : EntitySystem
{
    [Dependency] private SharedStealthSystem _stealth = default!;

    private const float CloakVisibility = 0.1f;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AnomalyPhaseCloakToggleEvent>(OnToggle);
    }

    private void OnToggle(AnomalyPhaseCloakToggleEvent args)
    {
        var uid = args.Performer;

        var fresh = !HasComp<StealthComponent>(uid);
        var stealth = EnsureComp<StealthComponent>(uid);

        if (fresh)
            _stealth.SetEnabled(uid, false, stealth);

        _stealth.SetVisibility(uid, CloakVisibility, stealth);

        _stealth.SetEnabled(uid, !stealth.Enabled, stealth);
        args.Handled = true;
    }
}
