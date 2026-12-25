using Content.Shared._Inferus.Treatment;
using Content.Shared.Body;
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

    // Inferus - the wound and targeting systems are gone with the old med stack, so treatments apply
    // to the whole body until the new surgery system arrives

    /// <summary>
    /// Whether the user can keep treating: alive and not in crit
    /// </summary>
    private bool UserKnockedOut(EntityUid user)
    {
        if (TerminatingOrDeleted(user))
            return true;

        return TryComp<MobStateComponent>(user, out var mobState) && mobState.CurrentState != MobState.Alive;
    }

    private TreatmentMinigameState BuildMinigameState(EntityUid item, TreatmentMinigameComponent game, EntityUid user)
    {
        // Inferus - no pain system here, only shock shakes the hand
        var shockRatio = 0f;
        if (TryComp<DamageableComponent>(user, out var damageable))
        {
            var damageDict = _damageable.GetPositiveDamage((user, damageable)).DamageDict;
            if (damageDict.TryGetValue("OrganShock", out var shockDamage))
                shockRatio = Math.Clamp(shockDamage.Float() / ShockFull, 0f, 1f);
        }

        var shake = game.Shake * (BaseShake + ShockShake * shockRatio);
        var hands = CompOrNull<SkilledHandsComponent>(user);
        shake *= hands?.ShakeMultiplier ?? 1f;

        var stackCount = TryComp<StackComponent>(item, out var stack) ? stack.Count : 1;

        // Inferus - the body itself is what is being treated now
        var partName = game.Target is { } target ? Name(target) : null;

        // The hand goes red with shock
        return new TreatmentMinigameState(shake, shockRatio, 1f, 1f, stackCount, partName, TreatmentLimbShape.Wide);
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

        ApplyMinigameHeal(healingEnt, targetEnt, user);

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
        EntityUid user)
    {
        TryComp<BloodstreamComponent>(target, out var bloodstream);

        if (healing.Comp.BloodlossModifier != 0 && bloodstream != null)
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