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

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AnomalyPhaseCloakToggleEvent>(OnToggle);
    }

    private void OnToggle(AnomalyPhaseCloakToggleEvent args)
    {
        var uid = args.Performer;

        // Default stealth values already fully hide the entity with a shimmer.
        var stealth = EnsureComp<StealthComponent>(uid);

        _stealth.SetEnabled(uid, !stealth.Enabled, stealth);
        args.Handled = true;
    }
}