using Content.Server.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.EntityTable;
using Content.Shared.EntityTable.Conditions;
using Content.Shared.GameTicking.Components;
using Content.Shared.GameTicking.Rules;
using Content.Shared.GameTicking.Rules.Components;
using Content.Shared._Starlight.GameTicking.Rules;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Starlight.GameTicking.Rules;

/// <summary>
/// A system to handle one-shot dynamic rules, with slightly different add/start semantics.
/// </summary>
public sealed partial class SubRuleSystem : GameRuleSystem<SubRuleComponent>
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private EntityTableSystem _entityTable = default!;
    [Dependency] private IRobustRandom _random = default!;

    protected override void Added(Entity<SubRuleComponent, GameRuleComponent> ent, ref GameRuleAddedEvent args)
    {
        base.Added(ent, ref args);

        var component = ent.Comp1;
        component.Budget = _random.Next(component.BudgetMin, component.BudgetMax);

        foreach (var rule in GetRuleSpawns((ent.Owner, component)))
        {
            // Inferus: renamed the inner variable; Inferus' GameTicker.AddGameRule returns the spawned rule entity.
            if (GameTicker.AddGameRule(rule) is not { } addedRule)
                continue;

            component.Rules.Add(addedRule.Owner);

            if (TryComp<DynamicRuleCostComponent>(addedRule.Owner, out var cost))
            {
                component.Budget -= cost.Cost;
                _adminLog.Add(LogType.EventRan, LogImpact.High, $"{ToPrettyString(ent.Owner)} ran rule {ToPrettyString(addedRule.Owner)} with cost {cost.Cost} on budget {component.Budget}.");
            }
            else
            {
                _adminLog.Add(LogType.EventRan, LogImpact.High, $"{ToPrettyString(ent.Owner)} ran rule {ToPrettyString(addedRule.Owner)} which had no cost.");
            }
        }
    }

    protected override void Started(Entity<SubRuleComponent, GameRuleComponent> ent, ref GameRuleStartedEvent args)
    {
        base.Started(ent, ref args);

        foreach (var ruleUid in ent.Comp1.Rules)
        {
            // If our use of subrule was to add a delayed rule, we need to avoid double-triggering it, as that'd cause it to immediately fire.
            if (HasComp<DelayedStartRuleComponent>(ruleUid))
                continue;

            if (TryComp<GameRuleComponent>(ruleUid, out var ruleComp))
                GameTicker.StartGameRule((ruleUid, ruleComp));
        }
    }

    protected override void Ended(Entity<SubRuleComponent> ent, ref GameRuleEndedEvent args)
    {
        base.Ended(ent, ref args);

        foreach (var rule in ent.Comp.Rules)
        {
            if (TryComp<GameRuleComponent>(rule, out var ruleComp))
                GameTicker.EndGameRule((rule, ruleComp));
        }
    }

    /// <summary>
    /// Generates and returns a list of randomly selected,
    /// valid rules to spawn based on <see cref="SubRuleComponent.Table"/>.
    /// </summary>
    private IEnumerable<EntProtoId> GetRuleSpawns(Entity<SubRuleComponent> entity)
    {
        // Inferus: Inferus' EntityTableContext has no dictionary constructor; use the collection initializer.
        var ctx = new EntityTableContext
        {
            { HasBudgetCondition.BudgetContextKey, entity.Comp.Budget },
        };

        return _entityTable.GetSpawns(entity.Comp.Table, ctx: ctx);
    }
}
