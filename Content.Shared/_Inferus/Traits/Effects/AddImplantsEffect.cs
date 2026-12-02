using Content.Shared._DV.Traits.Effects;
using Content.Shared.Implants;
using Robust.Shared.Prototypes;

namespace Content.Shared._Inferus.Traits.Effects;

/// <summary>
/// Implants the player immediately
/// </summary>
public sealed partial class AddImplantsEffect : IBaseTraitEffect
{
    /// <summary>
    /// The implants to add
    /// </summary>
    [DataField(required: true)]
    public List<EntProtoId> Implants = new();

    public void Apply(TraitEffectContext ctx)
    {
        var implants = ctx.EntMan.System<SharedSubdermalImplantSystem>();
        foreach (var implant in Implants)
        {
            implants.AddImplant(ctx.Player, implant);
        }
    }
}
