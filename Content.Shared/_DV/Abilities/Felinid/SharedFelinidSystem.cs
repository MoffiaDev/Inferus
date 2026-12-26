using Content.Shared._DV.Abilities;
using Content.Shared._DV.Abilities.Felinid;
using Content.Shared.Nutrition;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;

namespace Content.Shared._DV.Abilities.Felinid;

/// <summary>
/// Makes eating <see cref="FelinidFoodComponent"/> enable a felinids hairball action.
/// Other interactions are in the server system.
/// </summary>
public abstract partial class SharedFelinidSystem : EntitySystem
{
    // Inferus: Panta-Rhei's felinids used the Hunger system; Inferus uses Satiation instead.
    [Dependency] private SatiationSystem _satiation = default!;
    [Dependency] private ItemCougherSystem _cougher = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<FelinidFoodComponent, FullyEatenEvent>(OnMouseEaten);
    }

    private void OnMouseEaten(Entity<FelinidFoodComponent> ent, ref FullyEatenEvent args)
    {
        var user = args.User;
        if (!HasComp<FelinidComponent>(user) ||
            !TryComp<SatiationComponent>(user, out var satiation))
            return;

        _satiation.ModifyValue((user, satiation), SatiationSystem.Hunger, ent.Comp.BonusHunger);

        // Inferus: Panta-Rhei called EnableAction(user) unconditionally; guard it like
        // Inferus's ChitinidSystem does, so species without the component are a no-op.
        if (TryComp<ItemCougherComponent>(user, out var cougher))
            _cougher.EnableAction((user, cougher));
    }
}
