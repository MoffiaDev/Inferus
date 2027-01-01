// SPDX-FileCopyrightText: 2026 Steve <marlumpy@gmail.com>
// SPDX-License-Identifier: MIT

using Content.Shared.Body.Components;
using Content.Shared.EntityEffects; // Inferus - needed after namespace move
using Content.Shared.EntityEffects.Effects;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

namespace Content.Shared._Funkystation.EntityEffects.Effects.Solution; // Inferus - moved out of upstream namespace, collides with upstream AddReagentToBloodstream

public sealed partial class AddReagentToBloodstreamSystem : EntityEffectSystem<BloodstreamComponent, AddReagentToBloodstreamSolution>
{
    [Dependency] private SharedSolutionContainerSystem _solutionContainer = default!;

    protected override void Effect(Entity<BloodstreamComponent> entity, ref EntityEffectEvent<AddReagentToBloodstreamSolution> args)
    {
        var quantity = args.Effect.Amount * args.Scale;

        Entity<SolutionComponent>? solnEnt = null;

        if (_solutionContainer.ResolveSolution(entity.Owner, entity.Comp.BloodSolutionName, ref solnEnt, out _))
            _solutionContainer.TryAddReagent(solnEnt.Value, args.Effect.Reagent, quantity);
    }
}

public sealed partial class AddReagentToBloodstreamSolution : EntityEffectBase<AddReagentToBloodstreamSolution>
{
    [DataField(required: true)]
    public ProtoId<ReagentPrototype> Reagent;

    [DataField(required: true)]
    public FixedPoint2 Amount;
}
