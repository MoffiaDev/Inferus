using System;
using System.Linq;
using Content.Server._Inferus.Pursuer.Components;
using Content.Shared._Inferus.Antag;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.GameTicking.Components;
using Content.Shared.Item;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Pinpointer;
using Content.Shared.Pulling.Events;
using Content.Shared.Humanoid;
using Content.Shared.Speech;
using Content.Shared.Stunnable;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;

namespace Content.Server._Inferus.Pursuer;

/// <summary>
/// Handles the Pursuer's personal mechanics.
/// <list type="bullet">
/// <item>Speed ramps up as it takes damage (slow start, oppressive finish).</item>
/// <item>Immunity to knockdowns and stuns, and the inability to speak.</item>
/// <item>It cannot hold items (its pinpointer excepted) or pull anything.</item>
/// <item>Its punches inject a stimulant into victims so they can escape,
/// and deal bonus damage that scales with the distance to its target.</item>
/// </list>
/// </summary>
public sealed partial class PursuerSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private MovementSpeedModifierSystem _movement = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private MetaDataSystem _metaData = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PursuerComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<PursuerRuleComponent, AntagCharacterRenameEvent>(OnRename);
        SubscribeLocalEvent<PursuerComponent, DamageChangedEvent>(OnDamageChanged);
        SubscribeLocalEvent<PursuerComponent, KnockDownAttemptEvent>(OnKnockDownAttempt);
        SubscribeLocalEvent<PursuerComponent, StunnedEvent>(OnStunned);
        SubscribeLocalEvent<PursuerComponent, SpeakAttemptEvent>(OnSpeakAttempt);
        SubscribeLocalEvent<PursuerComponent, PickupAttemptEvent>(OnPickupAttempt);
        SubscribeLocalEvent<PursuerComponent, StartPullAttemptEvent>(OnStartPullAttempt);
        SubscribeLocalEvent<PursuerPunchComponent, MeleeHitEvent>(OnPunchHit);
    }

    /// <summary>
    /// The Pursuer never reveals who its player is: the body is renamed to a courtesy title built
    /// from the picked character's first initial, so the station only hears "Sir W" and never a name.
    /// </summary>
    private void OnRename(Entity<PursuerRuleComponent> rule, ref AntagCharacterRenameEvent args)
    {
        var first = args.Profile.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        var initial = first is { Length: > 0 } ? char.ToUpperInvariant(first[0]) : 'X';

        var key = args.Profile.Sex switch
        {
            Sex.Male => "antag-pursuer-name-sir",
            Sex.Female => "antag-pursuer-name-madam",
            // Nonbinary and it/its characters get the neutral courtesy title.
            _ => "antag-pursuer-name-mx",
        };

        _metaData.SetEntityName(args.Body, Loc.GetString(key, ("initial", initial.ToString())));
    }

    private void OnStartup(Entity<PursuerComponent> ent, ref ComponentStartup args)
    {
        ApplySpeed(ent, 0f);
    }

    private void OnDamageChanged(Entity<PursuerComponent> ent, ref DamageChangedEvent args)
    {
        if (!ent.Comp.SpeedRampEnabled)
            return;

        if (!TryComp<DamageableComponent>(ent, out var damageable))
            return;

        ApplySpeed(ent, (float)_damageable.GetTotalDamage(ent.Owner));
    }

    /// <summary>
    /// Lerps the Pursuer's speed from its initial values to its maximum values
    /// based on the total damage it has taken
    /// </summary>
    private void ApplySpeed(Entity<PursuerComponent> ent, float totalDamage)
    {
        var t = ent.Comp.RampDamage <= 0f
            ? 1f
            : Math.Clamp(totalDamage / ent.Comp.RampDamage, 0f, 1f);

        var walk = MathHelper.Lerp(ent.Comp.InitialWalkSpeed, ent.Comp.MaxWalkSpeed, t);
        var sprint = MathHelper.Lerp(ent.Comp.InitialSprintSpeed, ent.Comp.MaxSprintSpeed, t);

        var move = EnsureComp<MovementSpeedModifierComponent>(ent);
        _movement.ChangeBaseSpeed(ent, walk, sprint, move.Acceleration, move);
    }

    private void OnKnockDownAttempt(Entity<PursuerComponent> ent, ref KnockDownAttemptEvent args)
    {
        args.Cancelled = true;
    }

    private void OnStunned(Entity<PursuerComponent> ent, ref StunnedEvent args)
    {
        // The Pursuer is immune to stuns!
        RemCompDeferred<StunnedComponent>(ent);
    }

    private void OnSpeakAttempt(Entity<PursuerComponent> ent, ref SpeakAttemptEvent args)
    {
        args.Cancel();
    }

    private void OnPickupAttempt(Entity<PursuerComponent> ent, ref PickupAttemptEvent args)
    {
        // The Pursuer's claws can't grip anything. Its pinpointer is the sole
        // exception: the tracker has to leave the pocket to be used.
        if (HasComp<PinpointerComponent>(args.Item))
            return;

        args.Cancel();
    }

    private void OnStartPullAttempt(Entity<PursuerComponent> ent, ref StartPullAttemptEvent args)
    {
        // No dragging people or furniture around.
        args.Cancel();
    }

    private void OnPunchHit(Entity<PursuerPunchComponent> weapon, ref MeleeHitEvent args)
    {
        if (args.HitEntities.Count == 0)
            return;

        var pursuer = FindPursuer(weapon.Owner);
        if (pursuer is not { } pursuerUid)
            return;

        foreach (var victim in args.HitEntities)
        {
            if (victim == pursuerUid || !Exists(victim))
                continue;

            // Punch damage scales with distance to the Pursuer:
            // heavy up close, weak from afar.
            var factor = 1f;
            var victimXform = Transform(victim);
            var pursuerXform = Transform(pursuerUid);
            if (weapon.Comp.MinDamageDistance > 0f && victimXform.MapID == pursuerXform.MapID)
            {
                var dist = (_transform.GetWorldPosition(victimXform) - _transform.GetWorldPosition(pursuerXform)).Length();
                var scale = 1f - Math.Clamp(dist / weapon.Comp.MinDamageDistance, 0f, 1f) * (1f - weapon.Comp.MinDamageScale);
                factor = Math.Clamp(scale, weapon.Comp.MinDamageScale, 1f);
            }

            if (weapon.Comp.ScaledDamage > 0f
                && _proto.TryIndex(weapon.Comp.ScaledDamageType, out var damageType))
            {
                var scaled = new DamageSpecifier(damageType, weapon.Comp.ScaledDamage * factor);
                _damageable.TryChangeDamage(victim, scaled);
            }

            // Inject a stimulant so the punched party can escape.
            if (weapon.Comp.EscapeDose > 0f
                && TryComp<SolutionComponent>(victim, out var solution))
            {
                _solution.TryAddReagent((victim, solution), weapon.Comp.EscapeReagent, weapon.Comp.EscapeDose, out _);
            }
        }
    }

    /// <summary>
    /// Walks up the transform tree from a held weapon to find the Pursuer wielding it.
    /// </summary>
    private EntityUid? FindPursuer(EntityUid weapon)
    {
        var current = weapon;
        for (var i = 0; i < 6; i++)
        {
            if (TryComp<PursuerComponent>(current, out _))
                return current;

            current = Transform(current).ParentUid;
            if (!Exists(current))
                return null;
        }

        return null;
    }
}
