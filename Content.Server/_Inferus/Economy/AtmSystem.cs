using Content.Server.Hands.Systems;
using Content.Server.Mind;
using Content.Server.Stack;
using Content.Shared._Inferus.Economy;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.Cargo.Components;
using Content.Shared.Interaction;
using Content.Shared.Mind;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Content.Shared.UserInterface;
using Robust.Server.Player;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Enums;
using Robust.Shared.Player;

namespace Content.Server._Inferus.Economy;

/// <summary>
/// Server side of the Inferus ATM: withdraw credits as physical credit cash, deposit credit cash
/// (with a fee), and transfer credits to another character by name. Only credit cash is accepted:
/// plain spesos cannot be used in its place.
/// Loosely based on the Starlight fork's ATM
/// (https://github.com/ss14Starlight/space-station-14), rebuilt around per-character balances.
/// </summary>
public sealed partial class AtmSystem : EntitySystem
{
    [Dependency] private CharacterBalanceSystem _balances = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private MindSystem _mind = default!;
    [Dependency] private HandsSystem _hands = default!;
    [Dependency] private StackSystem _stack = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;

    private readonly object _transferLock = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AtmComponent, BoundUIOpenedEvent>(OnUiOpened);
                SubscribeLocalEvent<AtmComponent, ActivatableUIOpenAttemptEvent>(OnUiOpenAttempt);
        SubscribeLocalEvent<CashComponent, AfterInteractEvent>(OnCashInteract);

        Subs.BuiEvents<AtmComponent>(AtmUiKey.Key, subs =>
        {
            subs.Event<AtmWithdrawMessage>(OnWithdraw);
            subs.Event<AtmTransferMessage>(OnTransfer);
        });
    }

    private void OnUiOpened(Entity<AtmComponent> ent, ref BoundUIOpenedEvent args)
    {
        PushState(ent, args.Actor);
    }

    private void OnUiOpenAttempt(Entity<AtmComponent> ent, ref ActivatableUIOpenAttemptEvent args)
    {
        // Ghosts and other non-players have no balance to show.
        if (!_players.TryGetSessionByEntity(args.User, out _))
            args.Cancel();
    }

    private void OnWithdraw(EntityUid uid, AtmComponent component, AtmWithdrawMessage args)
    {
        if (args.Amount is <= 0 or > 1000000)
            return;

        var amount = Math.Min(args.Amount, component.MaxTransaction);

        if (!_balances.TryGetBalance(args.Actor, out var balance) || balance < amount)
        {
            _popup.PopupEntity(Loc.GetString("inferus-economy-atm-insufficient-funds", ("amount", amount)), uid, args.Actor);
            PushState(uid, args.Actor);
            return;
        }

        if (!_balances.TryUpdateBalance(args.Actor, -amount))
            return;

        // Withdraw as physical credit cash, one-to-one.
        // If the hands are full the cash lands at the machine instead.
        var cash = Spawn(component.CashPrototype, Transform(uid).Coordinates);
        if (TryComp<StackComponent>(cash, out var stack))
            _stack.SetCount((cash, stack), amount);

        if (!_hands.TryPickup(args.Actor, cash))
            _popup.PopupEntity(Loc.GetString("inferus-economy-atm-cash-left"), uid, args.Actor);

        _audio.PlayPredicted(component.WithdrawSound, uid, args.Actor);
        _adminLog.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(args.Actor):player} withdrew {amount} credits from {ToPrettyString(uid):entity}");

        PushState(uid, args.Actor);
    }

    private void OnCashInteract(Entity<CashComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Target is not { } target || args.Handled || !args.CanReach)
            return;

        if (!TryComp<AtmComponent>(target, out var atm))
            return;

        if (!TryComp<StackComponent>(ent, out var stack))
            return;

        var count = (int)stack.Count;
        if (count <= 0)
            return;

        // Credit cash converts one-to-one; plain spesos converts at half value, rounded
        // down. The machine keeps its fee out of whatever credits remain.
        var value = HasComp<CreditCashComponent>(ent) ? count : count / 2;
        var credited = (int)Math.Floor(value * (1f - Math.Clamp(atm.DepositFee, 0f, 0.9f)));
        if (credited <= 0)
        {
            _popup.PopupEntity(Loc.GetString("inferus-economy-atm-deposit-too-small", ("count", count)), ent, args.User);
            return;
        }

        args.Handled = true;

        if (_balances.TryUpdateBalance(args.User, credited))
        {
            _audio.PlayPredicted(atm.DepositSound, target, args.User);
            _popup.PopupEntity(Loc.GetString("inferus-economy-atm-deposited",
                ("amount", credited),
                ("fee", count - credited)), ent, args.User);
            QueueDel(ent);
        }
    }

    private void OnTransfer(EntityUid uid, AtmComponent component, AtmTransferMessage args)
    {
        if (args.Amount is <= 0 or > 1000000)
            return;

        var amount = Math.Min(args.Amount, component.MaxTransaction);
        var recipient = args.RecipientName.Trim();

        if (string.IsNullOrWhiteSpace(recipient) || recipient.Length > 64)
        {
            PushState(uid, args.Actor, Loc.GetString("inferus-economy-atm-transfer-error-invalid-name"), isError: true);
            return;
        }

        lock (_transferLock)
        {
            if (!_balances.TryGetBalance(args.Actor, out var balance) || balance < amount)
            {
                PushState(uid, args.Actor, Loc.GetString("inferus-economy-atm-insufficient-funds", ("amount", amount)), isError: true);
                return;
            }

            if (!_players.TryGetSessionByEntity(args.Actor, out var senderSession))
            {
                PushState(uid, args.Actor, Loc.GetString("inferus-economy-atm-transfer-error-generic"), isError: true);
                return;
            }

            // Find the unique in-game character with a matching name whose balance is cached,
            // so the credit cannot fail halfway through.
            ICommonSession? recipientSession = null;
            var matches = 0;
            var selfMatch = false;

            foreach (var session in _players.Sessions)
            {
                if (session.Status != SessionStatus.InGame)
                    continue;
                if (!_mind.TryGetMind(session.UserId, out var mindId, out var mind) || mindId is not { } || mind == null)
                    continue;
                if (!string.Equals(mind.CharacterName, recipient, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (session == senderSession)
                {
                    selfMatch = true;
                    continue;
                }

                if (!_balances.TryGetBalance(session, out _, load: false))
                    continue;

                matches++;
                recipientSession = session;
            }

            if (matches == 0)
            {
                var key = selfMatch
                    ? "inferus-economy-atm-transfer-error-self"
                    : "inferus-economy-atm-transfer-error-no-recipient";
                PushState(uid, args.Actor, Loc.GetString(key), isError: true);
                return;
            }

            if (matches > 1)
            {
                PushState(uid, args.Actor, Loc.GetString("inferus-economy-atm-transfer-error-ambiguous"), isError: true);
                return;
            }

            if (!_balances.TryUpdateBalance(recipientSession!, amount))
            {
                PushState(uid, args.Actor, Loc.GetString("inferus-economy-atm-transfer-error-generic"), isError: true);
                return;
            }

            _balances.TryUpdateBalance(args.Actor, -amount);

            if (_mind.TryGetMind(senderSession.UserId, out _, out var senderMind) && senderMind != null
                && recipientSession!.AttachedEntity is { } recipientMob)
            {
                var senderName = senderMind.CharacterName ?? Loc.GetString("inferus-economy-anonymous");
                _popup.PopupEntity(Loc.GetString("inferus-economy-atm-transfer-received",
                    ("amount", amount),
                    ("sender", senderName)), recipientMob, recipientMob);
            }

            _adminLog.Add(LogType.Action, LogImpact.Medium,
                $"{ToPrettyString(args.Actor):player} transferred {amount} credits to {recipient:character} via {ToPrettyString(uid):entity}");

            PushState(uid, args.Actor, Loc.GetString("inferus-economy-atm-transfer-sent", ("amount", amount), ("recipient", recipient)));
        }
    }

    private void PushState(EntityUid uid, EntityUid actor, string? message = null, bool isError = false)
    {
        _balances.TryGetBalance(actor, out var balance);
        _ui.SetUiState(uid, AtmUiKey.Key, new AtmUiState(balance, message, isError));
    }
}