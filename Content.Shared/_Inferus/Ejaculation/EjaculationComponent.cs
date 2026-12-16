using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Inferus.Ejaculation;

/// <summary>
/// Allows an entity to ejaculate from a solution.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class EjaculationComponent : Component
{
    /// <summary>
    /// The proportion of solution ejected upon ejaculation.
    /// </summary>
    [DataField, AutoNetworkedField]
    public FixedPoint2 EjaculationProportion { get; set; } = EjaculationSystem.DefaultProportion;
    /// <summary>
    /// The reagent automatically regenerated for ejaculation.
    /// </summary>
    [DataField, AutoNetworkedField]
    public EjaculationReagentType EjaculationReagent { get; set; } = EjaculationReagentType.Cum;
    /// <summary>
    /// The capacity of the solution store used for ejaculation.
    /// </summary>
    [DataField, AutoNetworkedField]
    public FixedPoint2 EjaculationCapacity { get; set; } = EjaculationSystem.DefaultCapacity;
    /// <summary>
    /// The amount of reagent refilled in the solution every second.
    /// </summary>
    [DataField, AutoNetworkedField]
    public FixedPoint2 EjaculationRecovery { get; set; } = EjaculationSystem.DefaultRecovery;

    /// <summary>
    /// How often the reagent should tick refilling.
    /// </summary>
    [DataField, AutoNetworkedField]
    public TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// The name of the solution to store ejaculate in. Will create it if it doesn't exist.
    /// </summary>
    [DataField, AutoNetworkedField]
    public string SolutionName = "INFBalls";

    /// <summary>
    /// The sound to play upon ejaculation.
    /// </summary>
    [DataField, AutoNetworkedField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/Effects/Fluids/splat.ogg");

    public TimeSpan NextUpdate = TimeSpan.Zero;
    public Entity<SolutionComponent>? Solution = null;
}
