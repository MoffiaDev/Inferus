using Content.Server.Preferences.Managers;
using Content.Server.GameTicking.Rules;
using Content.Server.Ghost.Roles;
using Content.Server.Ghost.Roles.Components;
using Content.Server.Popups;
using Content.Shared.Antag;
using Content.Shared.Antag.Components;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Components;
using Content.Shared._Inferus.Antag;
using Content.Shared.Ghost.Roles.Components;
using Content.Shared.Ghost.Components;
using Content.Shared.Popups;
using Content.Shared.Roles;
using Robust.Shared.Enums;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._Inferus.Antag;

/// <summary>
/// Ghost-role antagonist rules (ninja, nuclear operatives, pursuers, ...) let the player pick
/// which of their characters the new body becomes. The body is not spawned at assignment time:
/// this system prompts the client with a choice window, and on the player's pick completes the
/// deferred antag assignment so the body spawns already wearing the picked character (species,
/// gear, description and consent info included). Antags that keep the player's existing body
/// (traitors and the like) are left alone.
/// </summary>
public sealed partial class AntagCharacterChoiceSystem : EntitySystem
{
    [Dependency] private IServerPreferencesManager _prefs = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private AntagSelectionSystem _antagSelection = default!;
    [Dependency] private AntagLoadProfileRuleSystem _loadProfile = default!;
    [Dependency] private GhostRoleSystem _ghostRoles = default!;
    [Dependency] private ISharedPlayerManager _playerManager = default!;
    [Dependency] private PopupSystem _popup = default!;

    private readonly Dictionary<NetUserId, (Entity<GameRuleComponent> Rule, string SpecifierId)> _pendingChoices = new();

    // Fixed-body ghost roles (rat king, mouse, ...) are previewed in a window before the take
    // goes through; the identifier is remembered so the confirm message can take the role.
    private readonly Dictionary<NetUserId, (EntityUid Role, uint Identifier)> _pendingGhostTakes = new();
    private readonly HashSet<NetUserId> _bypassGhostTakes = new();

    // A ghost role closes for everyone else the moment its preview prompt reaches the requesting
    // player; the hold lifts once they confirm, or a minute after they disconnect if they never
    // reconnect.
    private readonly Dictionary<uint, GhostRoleReservation> _roleReservations = new();
    private float _reservationSweep;

    private sealed class GhostRoleReservation
    {
        public EntityUid Role;
        public NetUserId Owner;
        public DateTime? DisconnectedSince;
    }

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GameRuleComponent, AntagCharacterChoicePromptEvent>(OnPrompt);
        SubscribeNetworkEvent<AntagCharacterChoiceMessage>(OnCharacterChoice);
        SubscribeNetworkEvent<GhostRoleTakeConfirmMessage>(OnConfirmGhostTake);
        _playerManager.PlayerStatusChanged += OnPlayerStatusChanged;
        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnPlayerSpawn);
    }

    /// <summary>
    /// Releases ghost role reservations once their owner has been gone for a full minute, so a
    /// dropped connection never leaves a role closed forever.
    /// </summary>
    public override void Update(float frameTime)
    {
        _reservationSweep += frameTime;
        if (_reservationSweep < 1f)
            return;

        _reservationSweep = 0f;

        var now = DateTime.UtcNow;
        List<uint>? expired = null;

        foreach (var (identifier, reservation) in _roleReservations)
        {
            if (_playerManager.TryGetSessionById(reservation.Owner, out _))
            {
                reservation.DisconnectedSince = null;
                continue;
            }

            reservation.DisconnectedSince ??= now;
            if (now - reservation.DisconnectedSince.Value >= TimeSpan.FromMinutes(1))
                (expired ??= []).Add(identifier);
        }

        if (expired is null)
            return;

        foreach (var identifier in expired)
        {
            if (_roleReservations.Remove(identifier, out var gone))
                _pendingGhostTakes.Remove(gone.Owner);
        }
    }

    /// <summary>
    /// Resends pending prompts when a session (re)connects, so a drop while a prompt was open
    /// does not strand the player. Server-driven on purpose so a client ping at connect time races
    /// the server's tick and gets dropped as a late entity message.
    /// </summary>
    private void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs args)
    {
        if (args.NewStatus != SessionStatus.Connected || args.OldStatus == SessionStatus.Connected)
            return;

        ResendPrompts(args.Session);
    }

    private void ResendPrompts(ICommonSession session)
    {
        if (_pendingChoices.TryGetValue(session.UserId, out var choice)
            && Exists(choice.Rule)
            && TryComp<AntagSelectionComponent>(choice.Rule, out var selection))
            RaiseNetworkEvent(BuildChoiceEvent(selection, choice.SpecifierId), session);

        if (_pendingGhostTakes.TryGetValue(session.UserId, out var take)
            && Exists(take.Role))
            RaiseNetworkEvent(BuildPreviewEvent(take.Role), session);
    }

    /// <summary>
    /// A player who joins the round as crew while a ghost-role prompt is pending has decided not
    /// to take the antagonist body; drop the pending state so it cannot spawn a second body later.
    /// </summary>
    private void OnPlayerSpawn(PlayerSpawnCompleteEvent args)
    {
        if (_pendingChoices.Remove(args.Player.UserId, out var choice))
            Log.Warning($"Dropped pending ghost-role antag choice for {args.Player.Name}: they joined the round as crew instead.");

        if (_pendingGhostTakes.Remove(args.Player.UserId, out _))
            Log.Warning($"Dropped pending ghost role preview for {args.Player.Name}: they joined the round instead.");
    }

    /// <summary>
    /// Called by the ghost role system right before a take would go through. Fixed-body ghost
    /// roles return true: the take is held back and the client is sent a preview-only window
    /// (no character list, since the body is fixed). Returns false for everything else so the
    /// normal flow continues.
    /// </summary>
    public bool OnGhostRoleTakeRequest(ICommonSession session, EntityUid role, uint identifier)
    {
        if (_bypassGhostTakes.Contains(session.UserId))
            return false;

        if (!TryComp<GhostRoleMobSpawnerComponent>(role, out var spawner) || spawner.Prototype is not { } prototype)
            return false;

        if (_roleReservations.TryGetValue(identifier, out var reserved))
        {
            if (reserved.Owner != session.UserId)
            {
                // The role belongs to someone else's open prompt: hold the take, no preview.
                if (session.AttachedEntity is { } ghost)
                    _popup.PopupEntity(Loc.GetString("ghost-role-reserved-popup"), ghost, ghost, PopupType.SmallCaution);

                return true;
            }

            // Their own reservation: refresh the preview instead of stacking state.
            RaiseNetworkEvent(BuildPreviewEvent(role), session);
            _ghostRoles.CloseEui(session);
            return true;
        }

        _roleReservations[identifier] = new GhostRoleReservation { Role = role, Owner = session.UserId };

        _roleReservations[identifier] = new GhostRoleReservation { Role = role, Owner = session.UserId };

        _pendingGhostTakes[session.UserId] = (role, identifier);

        RaiseNetworkEvent(BuildPreviewEvent(role), session);

        // The preview window replaces the ghost-roles menu; leaving both open stacks them.
        _ghostRoles.CloseEui(session);

        return true;
    }

    private GhostRolePreviewEvent BuildPreviewEvent(EntityUid role)
    {
        var ghostRole = Comp<GhostRoleComponent>(role);
        var spawner = Comp<GhostRoleMobSpawnerComponent>(role);

        return new GhostRolePreviewEvent
        {
            MobPrototype = spawner.Prototype is { } prototype ? prototype.Id : string.Empty,
            RoleName = ghostRole.RoleName,
            RoleDescription = ghostRole.RoleDescription,
        };
    }

    private void OnConfirmGhostTake(GhostRoleTakeConfirmMessage msg, EntitySessionEventArgs args)
    {
        var session = args.SenderSession;

        if (!_pendingGhostTakes.Remove(session.UserId, out var pending))
            return;

        if (!Exists(pending.Role))
            return;

        _bypassGhostTakes.Add(session.UserId);
        _ghostRoles.Takeover(session, pending.Identifier);
        _bypassGhostTakes.Remove(session.UserId);

        _roleReservations.Remove(pending.Identifier);
    }

    private void OnPrompt(Entity<GameRuleComponent> rule, ref AntagCharacterChoicePromptEvent args)
    {
        if (args.Session is not { } session)
            return;

        if (!TryComp<AntagSelectionComponent>(rule, out var selection))
        {
            Log.Warning($"Ghost-role antag prompt for {session.Name} raised on rule {ToPrettyString(rule)} without an AntagSelection component.");
            return;
        }

        _pendingChoices[args.Session.UserId] = (rule, args.SpecifierId);
        RaiseNetworkEvent(BuildChoiceEvent(selection, args.SpecifierId), session);

        // The choice window replaces the ghost-roles menu; leaving both open stacks them.
        _ghostRoles.CloseEui(session);
    }

    private void OnCharacterChoice(AntagCharacterChoiceMessage msg, EntitySessionEventArgs args)
    {
        if (!_pendingChoices.Remove(args.SenderSession.UserId, out var choice))
            return;

        var session = args.SenderSession;

        // Reject stale or forged slots instead of silently keeping the default character.
        if (_prefs.GetPreferencesOrNull(session.UserId) is not { } preferences
            || !preferences.Characters.TryGetValue(msg.CharacterSlot, out var profile))
            return;

        // If they spawned as crew in the meantime (lobby join, rejoin), never graft a second body.
        if (session.AttachedEntity is { } attached && !HasComp<GhostComponent>(attached))
        {
            Log.Warning($"Deferred character choice for {session.Name} refused: they already have a body.");
            return;
        }

        // The deferred spawn reads this override instead of the lobby-selected character.
        _loadProfile.SetProfileOverride(session.UserId, profile);
        var completed = _antagSelection.TryCompleteDeferredCharacterChoice(session);
        _loadProfile.ClearProfileOverride(session.UserId);

        if (!completed)
        {
            Log.Warning($"Deferred character choice for {session.Name} could not be completed; the rule may have ended.");
            return;
        }

        // The body already carries the picked character's name; antags that mask the player's
        // identity (the Pursuer) rename it from here.
        if (session.AttachedEntity is not { } body)
            return;

        RaiseLocalEvent(choice.Rule, new AntagCharacterRenameEvent(session, profile, body));
    }

    private AntagCharacterChoiceEvent BuildChoiceEvent(AntagSelectionComponent selection, string specifierId)
    {
        var evt = new AntagCharacterChoiceEvent();

        if (selection.AgentName is { } agentName)
            evt.Name = Loc.GetString(agentName);

        if (!_proto.TryIndex(specifierId, out AntagSpecifierPrototype? specifier))
            return evt;

        if (specifier.PrefRoles.Count > 0
            && _proto.TryIndex(specifier.PrefRoles[0], out AntagPrototype? antag))
        {
            if (evt.Name.Length == 0)
                evt.Name = Loc.GetString(antag.Name);
        }

        if (specifier.Briefing?.Text is { } briefing)
            evt.Description = Loc.GetString(briefing);

        if (specifier.StartingGear is { } gear
            && _proto.TryIndex(gear, out StartingGearPrototype? startingGear))
        {
            foreach (var (slot, prototype) in startingGear.Equipment)
                evt.Gear.Add(new AntagGearEntry { Slot = slot, Prototype = prototype });
        }

        return evt;
    }
}
