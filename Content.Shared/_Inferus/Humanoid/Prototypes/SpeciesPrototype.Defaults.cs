using Content.Shared.Humanoid.Markings;
using Robust.Shared.Prototypes;

namespace Content.Shared.Humanoid.Prototypes;

public sealed partial class SpeciesPrototype
{
    /// <summary>
    /// Eye color of a new character of this species. Black when unset, like every other species.
    /// </summary>
    [DataField]
    public Color? DefaultEyeColor;

    /// <summary>
    /// Markings, with their colors, that a new character of this species starts with.
    /// Used by species with a signature look, so the default character matches it.
    /// Unlike markings group defaults, these are not required and can be removed in the editor.
    /// </summary>
    [DataField]
    public List<SpeciesDefaultMarking> DefaultMarkings = new();
}

[DataDefinition]
public sealed partial class SpeciesDefaultMarking
{
    [DataField(required: true)]
    public ProtoId<MarkingPrototype> Id;

    /// <summary>
    /// One color per marking layer. Missing layers fall back to the marking's own coloring.
    /// </summary>
    [DataField]
    public List<Color> Colors = new();
}
