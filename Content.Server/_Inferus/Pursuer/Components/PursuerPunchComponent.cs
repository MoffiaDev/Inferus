using Content.Shared.Damage.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Server._Inferus.Pursuer.Components;

/// <summary>
/// Marks a melee weapon (e.g. the Pursuer's punch gloves) as the Pursuer's hunting weapon.
/// Punches inject a stimulant into the victim so they can escape, and deal extra damage
/// that scales with the distance between the Pursuer and its target.
/// See <see cref="PursuerSystem"/>.
/// </summary>
[RegisterComponent, Access(typeof(PursuerSystem))]
public sealed partial class PursuerPunchComponent : Component
{
    /// <summary>
    /// Reagent injected into hit targets to help them escape (hyperzine equivalent).
    /// </summary>
    [DataField]
    public string EscapeReagent = "Stimulants";

    /// <summary>
    /// Units of EscapeReagent injected per hit.
    /// </summary>
    [DataField]
    public float EscapeDose = 15f;

    /// <summary>
    /// Distance at which punch damage is at its weakest.
    /// </summary>
    [DataField]
    public float MinDamageDistance = 25f;

    /// <summary>
    /// Damage multiplier applied at MinDamageDistance and beyond.
    /// </summary>
    [DataField]
    public float MinDamageScale = 0.25f;

    /// <summary>
    /// Damage type of the bonus damage dealt on top of the weapon's base damage.
    /// </summary>
    [DataField]
    public ProtoId<DamageTypePrototype> ScaledDamageType = "Blunt";

    /// <summary>
    /// Bonus damage added on top of the weapon's base damage when the Pursuer is right next
    /// to its target. Scales linearly down to MinDamageScale * ScaledDamage at MinDamageDistance.
    /// </summary>
    [DataField]
    public float ScaledDamage = 25f;
}