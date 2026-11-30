using Content.Shared._Inferus.Treatment;
using Content.Shared._Shitmed.Surgery.Bleeding;
using Content.Shared._Shitmed.Surgery.Wounds.Components;
using Content.Shared._Shitmed.Surgery.Wounds.Systems;
using Content.Shared.Body;
using Content.Shared._Shitmed.Surgery.Consciousness;
using Content.Shared._Shitmed.Surgery.Pain;
using Content.Shared._Shitmed.Targeting;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Body.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Database;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.IdentityManagement;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Shared.Medical.Healing;

public sealed partial class HealingSystem
{
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private WoundSystem _wounds = default!;
    [Dependency] private LimbBleedingSystem _limbBleeding = default!;

    private const float BaseShake = 3f;
    private const float PainShake = 22f;
    private const float ShockShake = 14f;

    // The amount of OrganShock damage that counts as full shock for the hand
    private const float ShockFull = 100f;

    private void InitializeMinigame()
    {
        SubscribeLocalEvent<TreatmentMinigameComponent, TreatmentLapMessage>(OnMinigameLap);
        SubscribeLocalEvent<TreatmentMinigameComponent, BoundUIClosedEvent>(OnMinigameClosed);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_net.IsClient)
            return;

        var query = EntityQueryEnumerator<TreatmentMinigameComponent>();
        while (query.MoveNext(out var uid, out var game))
        {
            if (game.User is not { } user)
                continue;

            // Somebody who has been knocked out or is in crit cannot keep treating
            if (UserKnockedOut(user))
            {
                CloseMinigame(new Entity<TreatmentMinigameComponent>(uid, game), user);
                continue;
            }

            if (_timing.CurTime < game.NextRefresh)
                continue;

            game.NextRefresh = _timing.CurTime + TimeSpan.FromSeconds(1);
            _ui.SetUiState(uid, TreatmentMinigameUiKey.Key, BuildMinigameState(uid, game, user));
        }
    }

    // How big the ring is for the limb being treated, bigger limbs take longer to wrap
    private static float GetLimbScale(TargetBodyPart part)
    {
        return part switch
        {
            TargetBodyPart.LeftHand or TargetBodyPart.RightHand or TargetBodyPart.LeftFoot or TargetBodyPart.RightFoot => 0.6f,
            TargetBodyPart.Head => 0.85f,
            TargetBodyPart.LeftArm or TargetBodyPart.RightArm => 0.9f,
            TargetBodyPart.LeftLeg or TargetBodyPart.RightLeg => 1.1f,
            TargetBodyPart.Groin => 1f,
            TargetBodyPart.Chest => 1.25f,
            _ => 1f,
        };
    }

    // Arms lie across, legs stand up, the torso is a big band, and the small round parts are circles
    private static TreatmentLimbShape GetLimbShape(TargetBodyPart part)
    {
        return part switch
        {
            TargetBodyPart.LeftArm or TargetBodyPart.RightArm => TreatmentLimbShape.Horizontal,
            TargetBodyPart.LeftLeg or TargetBodyPart.RightLeg => TreatmentLimbShape.Vertical,
            TargetBodyPart.Head or TargetBodyPart.LeftHand or TargetBodyPart.RightHand
                or TargetBodyPart.LeftFoot or TargetBodyPart.RightFoot => TreatmentLimbShape.Round,
            _ => TreatmentLimbShape.Wide,
        };
    }

    /// <summary>
    /// The limb of a wound body the user has picked on their targeting doll, or null when it is missing or the user has no doll
    /// </summary>
    private Entity<OrganComponent, WoundableComponent>? GetTreatedLimb(EntityUid target, EntityUid user)
    {
        if (!TryComp<TargetingComponent>(user, out var targeting))
            return _wounds.FindWoundable(target, SharedTargetingSystem.ToOrganCategory(TargetBodyPart.Chest));

        return _wounds.FindWoundable(target, SharedTargetingSystem.ToOrganCategory(targeting.Target));
    }

    /// <summary>
    /// Whether one use of the treatment would do anything to the limb, healing its wounds or stopping it bleeding
    /// </summary>
    private bool LimbNeedsTreatment(Entity<HealingComponent> healing, Entity<WoundDamageModelComponent> body, Entity<OrganComponent, WoundableComponent> limb)
    {
        if (_wounds.WoundableHasHealable(body, limb, healing.Comp.Damage))
            return true;

        return healing.Comp.BloodlossModifier < 0 && _limbBleeding.IsBleeding(limb, limb.Comp2);
    }

    private bool UserKnockedOut(EntityUid user)
    {
        if (TerminatingOrDeleted(user))
            return true;

        if (TryComp<MobStateComponent>(user, out var mobState) && mobState.CurrentState != MobState.Alive)
            return true;

        return TryComp<ConsciousnessComponent>(user, out var consciousness) && consciousness.Unconscious;
    }

    private TreatmentMinigameState BuildMinigameState(EntityUid item, TreatmentMinigameComponent game, EntityUid user)
    {
        var painRatio = 0f;
        if (TryComp<PainComponent>(user, out var pain) && pain.MaxPain > 0f)
            painRatio = Math.Clamp(pain.Pain / pain.MaxPain, 0f, 1f);

        var hands = CompOrNull<SkilledHandsComponent>(user);
        var shockRatio = 0f;
        if (TryComp<DamageableComponent>(user, out var damageable))
        {
            var damageDict = _damageable.GetPositiveDamage((user, damageable)).DamageDict;
            if (damageDict.TryGetValue("OrganShock", out var shockDamage))
                shockRatio = Math.Clamp(shockDamage.Float() / ShockFull, 0f, 1f);
        }

        var shake = game.Shake * (BaseShake + PainShake * painRatio + ShockShake * shockRatio) * (hands?.ShakeMultiplier ?? 1f);
        var alertness = 1f;
        if (TryComp<ConsciousnessComponent>(user, out var consciousness))
            alertness = Math.Clamp((consciousness.Value - consciousness.PassOutAt) / MathF.Max(1f, consciousness.WoozyAt - consciousness.PassOutAt), 0f, 1f);

        // A drowsy hand shakes more as well as answering slower
        shake *= 1f + (1f - alertness);
        var limbScale = 1f;
        var limbShape = TreatmentLimbShape.Wide;
        if (TryComp<TargetingComponent>(user, out var targeting))
        {
            limbScale = GetLimbScale(targeting.Target);
            limbShape = GetLimbShape(targeting.Target);
        }

        var stackCount = TryComp<StackComponent>(item, out var stack) ? stack.Count : 1;

        // The name of the part being treated, so the user can see where the treatment goes
        string? partName = null;
        if (game.Target is { } target && HasComp<WoundDamageModelComponent>(target))
        {
            partName = GetTreatedLimb(target, user) is { } limb
                ? Name(limb)
                : Loc.GetString("treatment-part-missing");
        }

        // The hand goes red with whichever of pain and shock is worse
        return new TreatmentMinigameState(shake, Math.Max(painRatio, shockRatio), alertness, limbScale, stackCount, partName, limbShape);
    }

    private bool TryStartTreatmentMinigame(Entity<HealingComponent> healing, EntityUid target, EntityUid user)
    {
        if (!TryComp<TreatmentMinigameComponent>(healing, out var game) || !_ui.HasUi(healing.Owner, TreatmentMinigameUiKey.Key))
            return false;

        if (_net.IsClient)
            return true;

        if (!HasComp<ActorComponent>(user))
            return false;

        game.User = user;
        game.Target = target;
        game.LastLap = _timing.CurTime;
        game.NextRefresh = _timing.CurTime + TimeSpan.FromSeconds(1);

        _ui.SetUiState(healing.Owner, TreatmentMinigameUiKey.Key, BuildMinigameState(healing.Owner, game, user));
        _ui.TryOpenUi(healing.Owner, TreatmentMinigameUiKey.Key, user);
        return true;
    }

    private void OnMinigameLap(Entity<TreatmentMinigameComponent> ent, ref TreatmentLapMessage args)
    {
        if (ent.Comp.User != args.Actor
            || ent.Comp.User is not { } user
            || ent.Comp.Target is not { } target
            || !TryComp<HealingComponent>(ent, out var healing)
            || !TryComp<DamageableComponent>(target, out var damageable))
            return;

        if (_timing.CurTime - ent.Comp.LastLap < ent.Comp.MinLapTime)
            return;

        ent.Comp.LastLap = _timing.CurTime;

        var healingEnt = new Entity<HealingComponent>(ent.Owner, healing);
        var targetEnt = new Entity<DamageableComponent>(target, damageable);

        // The item has to stay in the user's hand, a pocketed or handed over stack ends the treatment
        if (!_hands.IsHolding(user, ent.Owner))
        {
            CloseMinigame(ent, user);
            return;
        }

        if ((user != target && !_interactionSystem.InRangeUnobstructed(user, target)) || !HasDamage(healingEnt, targetEnt))
        {
            FinishMinigame(ent, user, target);
            return;
        }

        // Wound bodies are treated one part at a time, the part picked on the targeting doll
        Entity<OrganComponent, WoundableComponent>? limb = null;
        if (TryComp<WoundDamageModelComponent>(target, out var woundModel))
        {
            var body = new Entity<WoundDamageModelComponent>(target, woundModel);
            limb = GetTreatedLimb(target, user);
            if (limb == null)
            {
                _popupSystem.PopupEntity(Loc.GetString("treatment-part-missing-popup"), target, user);
                return;
            }

            // Nothing to do on this part, the user can pick another one without losing any of the stack
            if (!LimbNeedsTreatment(healingEnt, body, limb.Value))
            {
                _popupSystem.PopupEntity(Loc.GetString("treatment-part-done", ("part", limb.Value.Owner)), target, user);
                return;
            }
        }

        ApplyMinigameHeal(healingEnt, targetEnt, user, limb);

        if (limb is { } treated && woundModel != null && !LimbNeedsTreatment(healingEnt, (target, woundModel), treated) && HasDamage(healingEnt, targetEnt))
            _popupSystem.PopupEntity(Loc.GetString("treatment-part-done", ("part", treated.Owner)), target, user);

        var last = true;
        TryComp<StackComponent>(ent, out var stack);
        if (stack != null)
            last = stack.Count <= 1;

        var done = last || !HasDamage(healingEnt, targetEnt);
        if (done)
            _popupSystem.PopupEntity(Loc.GetString("medical-item-finished-using", ("item", ent.Owner)), target, user);

        if (stack != null)
            _stacks.ReduceCount((ent.Owner, stack), 1);
        else
            QueueDel(ent);

        if (done && !last)
            CloseMinigame(ent, user);
        else if (!done)
            _ui.SetUiState(ent.Owner, TreatmentMinigameUiKey.Key, BuildMinigameState(ent.Owner, ent.Comp, user));
    }

    private void ApplyMinigameHeal(
        Entity<HealingComponent> healing,
        Entity<DamageableComponent> target,
        EntityUid user,
        Entity<OrganComponent, WoundableComponent>? limb)
    {
        TryComp<BloodstreamComponent>(target, out var bloodstream);

        // On a wound body only a bleeding part gets its bleeding slowed
        var bleedingHere = limb is not { } bleedLimb || _limbBleeding.IsBleeding(bleedLimb, bleedLimb.Comp2);
        if (healing.Comp.BloodlossModifier != 0 && bloodstream != null && bleedingHere)
        {
            var isBleeding = bloodstream.BleedAmount > 0;
            _bloodstreamSystem.TryModifyBleedAmount((target.Owner, bloodstream), healing.Comp.BloodlossModifier);
            if (isBleeding != bloodstream.BleedAmount > 0)
            {
                var popup = user == target.Owner
                    ? Loc.GetString("medical-item-stop-bleeding-self")
                    : Loc.GetString("medical-item-stop-bleeding", ("target", Identity.Entity(target.Owner, EntityManager)));
                _popupSystem.PopupEntity(popup, target, user);
            }
        }

        if (healing.Comp.ModifyBloodLevel != 0 && bloodstream != null)
            _bloodstreamSystem.TryModifyBloodLevel((target.Owner, bloodstream), healing.Comp.ModifyBloodLevel);

        var heal = healing.Comp.Damage * _damageable.UniversalTopicalsHealModifier;
        DamageSpecifier healed;
        if (limb is { } part && TryComp<WoundDamageModelComponent>(target, out var woundModel))
            healed = _wounds.HealWoundable((target.Owner, woundModel), part, heal, user);
        else
            _damageable.TryChangeDamage(target.Owner, heal, out healed, true, origin: user);

        _adminLogger.Add(LogType.Healed,
            $"{ToPrettyString(user):user} healed {ToPrettyString(target.Owner):target} for {healed.GetTotal():damage} damage");

        _audio.PlayPredicted(healing.Comp.HealingEndSound, target.Owner, user);
    }

    private void FinishMinigame(Entity<TreatmentMinigameComponent> ent, EntityUid user, EntityUid target)
    {
        _popupSystem.PopupEntity(Loc.GetString("medical-item-finished-using", ("item", ent.Owner)), target, user);
        CloseMinigame(ent, user);
    }

    private void CloseMinigame(Entity<TreatmentMinigameComponent> ent, EntityUid user)
    {
        ent.Comp.User = null;
        ent.Comp.Target = null;
        _ui.CloseUi(ent.Owner, TreatmentMinigameUiKey.Key, user);
    }

    private void OnMinigameClosed(Entity<TreatmentMinigameComponent> ent, ref BoundUIClosedEvent args)
    {
        if (args.UiKey is not TreatmentMinigameUiKey || ent.Comp.User != args.Actor)
            return;

        ent.Comp.User = null;
        ent.Comp.Target = null;
    }
}
