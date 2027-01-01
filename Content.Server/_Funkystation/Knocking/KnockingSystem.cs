using Content.Shared.CombatMode;
using Content.Shared.Doors.Components;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Popups;
using Content.Shared.Tools.Systems; // Inferus
using Content.Shared.Verbs;
using Content.Shared.Weapons.Melee.Events; // Inferus
using Robust.Shared.Audio.Systems;
using Robust.Shared.Timing;

namespace Content.Server._Funkystation.Knocking;

// who's there :godo:
public sealed partial class KnockingSystem : EntitySystem
{
    [Dependency] private SharedAudioSystem _audio = null!;
    [Dependency] private SharedCombatModeSystem _combat = null!;
    [Dependency] private SharedPopupSystem _popup = null!;
    [Dependency] private WeldableSystem _weld = null!; // Inferus
    [Dependency] private IGameTiming _timing = null!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<KnockableComponent, GetVerbsEvent<AlternativeVerb>>(OnGetVerbs);
        // Inferus start - default knock on stuck doors, pound on unarmed hits
        SubscribeLocalEvent<KnockableComponent, ActivateInWorldEvent>(OnActivate);
        SubscribeLocalEvent<KnockableComponent, GettingAttackedAttemptEvent>(OnGettingAttacked);
        // Inferus end
    }

    private void OnGetVerbs(Entity<KnockableComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess || args.Hands == null || !IsShut(ent))
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString(_combat.IsInCombatMode(user) ? "funky-knocking-verb-pound" : "funky-knocking-verb-knock"),
            Priority = -1, // anything else goes first
            Act = () => Knock(ent, user),
        });
    }

    // Inferus - clicking a bolted or welded door knocks by default, no alt-click needed
    private void OnActivate(Entity<KnockableComponent> ent, ref ActivateInWorldEvent args)
    {
        if (!args.Complex || !IsStuck(ent))
            return;

        Knock(ent, args.User);
    }

    // Inferus start - hitting a door unarmed in combat mode makes it bang;
    // armed hits keep their normal hit sound
    private void OnGettingAttacked(Entity<KnockableComponent> ent, ref GettingAttackedAttemptEvent args)
    {
        if (args.Weapon is { } weapon && weapon != args.Attacker)
            return;

        if (!_combat.IsInCombatMode(args.Attacker))
            return;

        Knock(ent, args.Attacker);
    }

    private bool IsStuck(Entity<KnockableComponent> ent)
    {
        if (TryComp<DoorBoltComponent>(ent, out var bolts) && bolts.BoltsDown)
            return true;

        if (_weld.IsWelded(ent))
            return true;

        return false;
    }
    // Inferus end

    private void Knock(Entity<KnockableComponent> ent, EntityUid user)
    {
        if (_timing.CurTime < ent.Comp.NextKnock)
            return;

        ent.Comp.NextKnock = _timing.CurTime + ent.Comp.Delay;

        var angry = _combat.IsInCombatMode(user);
        _audio.PlayPvs(angry ? ent.Comp.PoundSound : ent.Comp.KnockSound, ent);

        if (angry)
            _popup.PopupEntity(Loc.GetString("funky-knocking-pound"), ent, PopupType.MediumCaution);
        else
            _popup.PopupEntity(Loc.GetString("funky-knocking-knock"), ent);
    }

    private bool IsShut(EntityUid uid)
    {
        // Inferus - was `Closed or Welded or Denying`; this repo has no DoorState.Welded, welded doors stay Closed
        return !TryComp<DoorComponent>(uid, out var door) || door.State is DoorState.Closed or DoorState.Denying;
    }
}
