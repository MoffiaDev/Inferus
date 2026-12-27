namespace Content.Server._Inferus.Pursuer.Components;

/// <summary>
/// Marks an entity as the Pursuer and stores its chase tuning.
/// Speed ramps up as the Pursuer takes damage; see <see cref="PursuerSystem"/>.
/// </summary>
[RegisterComponent, Access(typeof(PursuerSystem))]
public sealed partial class PursuerComponent : Component
{
    /// <summary>
    /// The Pursuer's starting walk speed. Deliberately slow so the target can escape.
    /// </summary>
    [DataField]
    public float InitialWalkSpeed = 2f;

    /// <summary>
    /// The Pursuer's starting sprint speed.
    /// </summary>
    [DataField]
    public float InitialSprintSpeed = 2.5f;

    /// <summary>
    /// Maximum walk speed reached once the Pursuer has taken RampDamage damage.
    /// </summary>
    [DataField]
    public float MaxWalkSpeed = 5f;

    /// <summary>
    /// Maximum sprint speed reached once the Pursuer has taken RampDamage damage.
    /// </summary>
    [DataField]
    public float MaxSprintSpeed = 6.5f;

    /// <summary>
    /// Total damage taken at which the Pursuer reaches its maximum speed.
    /// </summary>
    [DataField]
    public float RampDamage = 150f;

    /// <summary>
    /// If false, the speed ramp is disabled and the Pursuer keeps its initial speed.
    /// </summary>
    [DataField]
    public bool SpeedRampEnabled = true;
}