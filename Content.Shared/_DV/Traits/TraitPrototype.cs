using Content.Shared._DV.Traits.Conditions;
using Content.Shared._DV.Traits.Effects;
using Content.Shared.Humanoid.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared._DV.Traits;

/// <summary>
/// Prototype for a character trait in DeltaV.
/// Traits modify character behavior through condition-checked effects.
/// </summary>
[Prototype]
public sealed partial class TraitPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// Localization key for the trait's display name.
    /// </summary>
    [DataField(required: true)]
    public LocId Name;

    /// <summary>
    /// Localization key for the trait's description.
    /// </summary>
    [DataField(required: true)]
    public LocId Description;

    /// <summary>
    /// The category this trait belongs to.
    /// </summary>
    [DataField] // Inferus: compatibility with existing traits.
    public ProtoId<TraitCategoryPrototype> Category = "Misc";

    /// <summary>
    /// How many trait points this trait costs (positive) or grants (negative).
    /// </summary>
    [DataField]
    public int Cost = 0; // Inferus: retain the old default for existing trait YAML.

    /// <summary>
    /// Conditions that must be met for this trait to be selectable and applied.
    /// All conditions must pass for the trait to be valid.
    /// </summary>
    [DataField]
    public List<BaseTraitCondition> Conditions = new();

    /// <summary>
    /// Effects to apply to the entity when this trait is selected.
    /// Effects are applied in order.
    /// </summary>
    [DataField]
    public List<IBaseTraitEffect> Effects = new();

    /// <summary>
    /// Other traits that are mutually exclusive with this one.
    /// </summary>
    [DataField]
    public List<ProtoId<TraitPrototype>> Conflicts = new();

    // Inferus - traits listed here are automatically selected when the profile uses that species.
    [DataField]
    public List<ProtoId<SpeciesPrototype>> DefaultForSpecies = new();

    // Inferus - internal default traits should not appear as duplicate selectable traits in the editor.
    [DataField]
    public bool Hidden;
}

