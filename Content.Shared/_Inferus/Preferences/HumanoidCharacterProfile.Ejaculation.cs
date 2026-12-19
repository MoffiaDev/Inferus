using System.Linq;
using Content.Shared._Inferus.Ejaculation;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Preferences;

public sealed partial class HumanoidCharacterProfile
{
    /// <summary>
    /// Whether ejaculation is enabled.
    /// </summary>
    [DataField]
    public bool EjaculationEnabled { get; set; } = false;
    /// <summary>
    /// The proportion of solution ejected upon ejaculation.
    /// </summary>
    [DataField]
    public FixedPoint2 EjaculationProportion { get; set; } = EjaculationSystem.DefaultProportion;
    /// <summary>
    /// The reagent automatically regenerated for ejaculation.
    /// </summary>
    [DataField]
    public EjaculationReagentType EjaculationReagent { get; set; } = EjaculationReagentType.Cum;
    /// <summary>
    /// The capacity of the solution store used for ejaculation.
    /// </summary>
    [DataField]
    public FixedPoint2 EjaculationCapacity { get; set; } = EjaculationSystem.DefaultCapacity;
    /// <summary>
    /// The amount of reagent refilled in the solution every second.
    /// </summary>
    [DataField]
    public FixedPoint2 EjaculationRecovery { get; set; } = EjaculationSystem.DefaultRecovery;

    public HumanoidCharacterProfile WithEjaculationProportion(FixedPoint2 v)
        => new(this) { EjaculationProportion = v };
    public HumanoidCharacterProfile WithEjaculationReagent(EjaculationReagentType v)
        => new(this) { EjaculationReagent = v };
    public HumanoidCharacterProfile WithEjaculationCapacity(FixedPoint2 v)
        => new(this) { EjaculationCapacity = v };
    public HumanoidCharacterProfile WithEjaculationRecovery(FixedPoint2 v)
        => new(this) { EjaculationRecovery = v };
    public HumanoidCharacterProfile WithEjaculationEnabled(bool v)
        => new(this) { EjaculationEnabled = v };
    private void EnsureValidEjaculationReagent(IPrototypeManager prototypeManager)
    {
        if ((int)EjaculationReagent < 0 || EjaculationReagent >= EjaculationReagentType._Max)
            EjaculationReagent = EjaculationReagentType.Cum;

        EjaculationProportion = FixedPoint2.Clamp(EjaculationProportion, EjaculationSystem.MinimumProportion, EjaculationSystem.MaximumProportion);
        EjaculationCapacity = FixedPoint2.Clamp(EjaculationCapacity, EjaculationSystem.MinimumCapacity, EjaculationSystem.MaximumCapacity);
        EjaculationRecovery = FixedPoint2.Clamp(EjaculationRecovery, EjaculationSystem.MinimumRecovery, EjaculationSystem.MaximumRecovery);
    }

    private bool EjaculationConfigEquals(HumanoidCharacterProfile other) =>
        EjaculationProportion == other.EjaculationProportion &&
        EjaculationCapacity == other.EjaculationCapacity &&
        EjaculationRecovery == other.EjaculationRecovery &&
        EjaculationReagent == other.EjaculationReagent &&
        EjaculationEnabled == other.EjaculationEnabled;
}
