using Content.Shared._DV.Traits.Effects;
using Content.Shared.Actions;
using Robust.Shared.Prototypes;

namespace Content.Shared._Euphoria.Traits.Effects;

/// <summary>
/// Grants an action to the player through a trait, without needing a dedicated component.
/// </summary>
public sealed partial class AddActionTraitEffect : IBaseTraitEffect
{
    [DataField(required: true)]
    public EntProtoId Action;

    public void Apply(TraitEffectContext ctx)
    {
        var actions = ctx.EntMan.System<ActionContainerSystem>();
        actions.AddAction(ctx.Player, Action.Id);
    }
}
