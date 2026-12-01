using Content.Shared.Humanoid.Markings;
using Content.Shared.Humanoid.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared.Humanoid;

public sealed partial class HumanoidCharacterAppearance
{
    /// <summary>
    /// Whether the species defines a signature look (default eye color or default markings).
    /// </summary>
    public static bool HasSpeciesDefaultLook(SpeciesPrototype species)
    {
        return species.DefaultEyeColor != null || species.DefaultMarkings.Count > 0;
    }

    /// <summary>
    /// Applies the species' <see cref="SpeciesPrototype.DefaultEyeColor"/> and <see cref="SpeciesPrototype.DefaultMarkings"/>,
    /// placing each marking on the organ that takes its layer.
    /// </summary>
    private static HumanoidCharacterAppearance ApplySpeciesDefaultLook(HumanoidCharacterAppearance appearance, SpeciesPrototype species)
    {
        if (!HasSpeciesDefaultLook(species))
            return appearance;

        var protoMan = IoCManager.Resolve<IPrototypeManager>();
        var markingManager = IoCManager.Resolve<MarkingManager>();
        var organs = markingManager.GetMarkingData(species.ID);
        var markings = appearance.Markings;

        foreach (var entry in species.DefaultMarkings)
        {
            if (!protoMan.TryIndex(entry.Id, out var markingProto))
                continue;

            var colors = MarkingColoring.GetMarkingLayerColors(markingProto, appearance.SkinColor, species.DefaultEyeColor ?? appearance.EyeColor, new());
            for (var i = 0; i < colors.Count && i < entry.Colors.Count; i++)
            {
                colors[i] = entry.Colors[i];
            }

            foreach (var (organ, data) in organs)
            {
                if (!data.Layers.Contains(markingProto.BodyPart))
                    continue;

                if (!markings.TryGetValue(organ, out var layers))
                    markings[organ] = layers = new();

                if (!layers.TryGetValue(markingProto.BodyPart, out var list))
                    layers[markingProto.BodyPart] = list = new();

                list.Add(new Marking(entry.Id, colors));
                break;
            }
        }

        return new HumanoidCharacterAppearance(species.DefaultEyeColor ?? appearance.EyeColor, appearance.SkinColor, markings);
    }
}
