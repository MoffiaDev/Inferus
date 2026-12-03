// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Goobstation.MartialArts.Components;
using Content.Shared._Goobstation.MartialArts.Events;
using Content.Shared.Interaction.Events;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Stunnable;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Prototypes;

namespace Content.Shared._Goobstation.MartialArts;

public abstract partial class SharedMartialArtsSystem
{
    private void InitializeDragon()
    {
        SubscribeLocalEvent<CanPerformComboComponent, DragonClawPerformedEvent>(OnDragonClaw);
        SubscribeLocalEvent<CanPerformComboComponent, DragonTailPerformedEvent>(OnDragonTail);
        SubscribeLocalEvent<CanPerformComboComponent, DragonStrikePerformedEvent>(OnDragonStrike);

        SubscribeLocalEvent<GrantKungFuDragonComponent, UseInHandEvent>(OnGrantCQCUse);

        SubscribeLocalEvent<DragonKungFuTimerComponent, AttackedEvent>(OnAttacked); // Inferus - buff is now a status effect
    }

    private void OnAttacked(Entity<DragonKungFuTimerComponent> ent, ref AttackedEvent args)
    {
        // Inferus - the buff lives on a status effect entity now
        if (!_newStatus.TryEffectsWithComp<DragonPowerBuffComponent>(ent, out var effects))
            return;

        if (_hands.TryGetActiveItem(ent.Owner, out _) // Only unarmed
            || !_blocker.CanInteract(ent, null)) // Should be able to interact
            return;

        foreach (var effect in effects)
        {
            var buff = effect.Comp1;
            args.ModifiersList.Add(buff.ModifierSet);

            // Works for both armed and unarmed attacks
            ApplyMultiplier(ent,
                buff.DamageMultiplier,
                0f,
                buff.AttackDamageBuffDuration,
                MartialArtModifierType.Damage);
        }
    }

    private void OnDragonStrike(Entity<CanPerformComboComponent> ent, ref DragonStrikePerformedEvent args)
    {
        if (!_proto.TryIndex(ent.Comp.BeingPerformed, out var proto)
            || !TryUseMartialArt(ent, proto, out var target, out var downed))
            return;

        if (!downed)
        {
            _popupSystem.PopupEntity(Loc.GetString("martial-arts-fail-target-standing"), ent, ent);
            return;
        }

        // Paralyze, not knockdown
        _stun.TryUpdateParalyzeDuration(target, proto.ParalyzeTime);
        DoDamage(ent, target, proto.DamageType, proto.ExtraDamage, out _);
        _audio.PlayPvs(args.Sound, target);
        ComboPopup(ent, target, proto.Name);
        ent.Comp.LastAttacks.Clear();
    }

    private void OnDragonTail(Entity<CanPerformComboComponent> ent, ref DragonTailPerformedEvent args)
    {
        if (!_proto.TryIndex(ent.Comp.BeingPerformed, out var proto)
            || !TryUseMartialArt(ent, proto, out var target, out var downed))
            return;

        if (TryComp<PullableComponent>(target, out var pullable))
            _pulling.TryStopPull(target, pullable, ent, true);

        if (downed)
            _stun.TryUpdateStunDuration(target, args.DownedParalyzeTime); // No stunlocks
        else
        {
            _stamina.TakeStaminaDamage(target, proto.StaminaDamage);
            _stun.TryKnockdown(target, proto.ParalyzeTime, true, true, proto.DropItems);
            DoDamage(ent, target, proto.DamageType, proto.ExtraDamage, out _);
        }

        _audio.PlayPvs(args.Sound, target);
        ComboPopup(ent, target, proto.Name);
        ent.Comp.LastAttacks.Clear();
    }


    private void OnDragonClaw(Entity<CanPerformComboComponent> ent, ref DragonClawPerformedEvent args)
    {
        if (!_proto.TryIndex(ent.Comp.BeingPerformed, out var proto)
            || !TryUseMartialArt(ent, proto, out var target, out _))
            return;
        _movementMod.TryUpdateMovementSpeedModDuration(target, MartsGenericSlow, args.SlowdownTime, args.WalkSpeedModifier, args.SprintSpeedModifier);
        _stamina.TakeStaminaDamage(target, proto.StaminaDamage);
        DoDamage(ent, target, proto.DamageType, proto.ExtraDamage, out _);
        _audio.PlayPvs(args.Sound, target);
        ComboPopup(ent, target, proto.Name);
        ent.Comp.LastAttacks.Clear();
    }
}
