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
    /// Reagent to automatically fill the solution with.
    /// </summary>
    [DataField, AutoNetworkedField]
    public ReagentId FillReagent = new("INFCum", null);
    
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
    /// The amount of solution regenerated per update, in units.
    /// </summary>
    [DataField, AutoNetworkedField]
    public FixedPoint2 RegenerationSpeed = 1.0f;
    
    /// <summary>
    /// The amount of reagent that the solution can store in total.
    /// </summary>
    [DataField, AutoNetworkedField]
    public FixedPoint2 SolutionCapacity = 20.0f;

    /// <summary>
    /// The proportion of reagent ejected upon ejaculation.
    /// </summary>
    [DataField, AutoNetworkedField]
    public FixedPoint2 EjaculationProportion = 0.70f;

    /// <summary>
    /// The sound to play upon ejaculation.
    /// </summary>
    [DataField, AutoNetworkedField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/Effects/Fluids/splat.ogg");
    
    public TimeSpan NextUpdate = TimeSpan.Zero;
    public Entity<SolutionComponent>? Solution = null;
}
