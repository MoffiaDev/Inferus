using Content.Server._CD.Records;
using Content.Server._Inferus.Records;
using Content.Server.GameTicking;
using Content.Server.Preferences.Managers;
using Content.Server.Station.Systems;
using Content.Shared._CD.Records;
using Content.Shared._Inferus.Medals;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.IdentityManagement;
using Content.Shared.Popups;
using Robust.Server.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Player;

namespace Content.Server._Inferus.Medals;

public sealed partial class MedalAwardSystem : EntitySystem
{
    [Dependency] private SharedMedalAwardSystem _medalAward = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private IdentitySystem _identity = default!;
    [Dependency] private CharacterRecordsSystem _characterRecords = default!;
    [Dependency] private IServerPreferencesManager _prefs = default!;
    [Dependency] private ServerGameTicker _ticker = default!;
    [Dependency] private ServerStationSystem _station = default!;

    private const int MaxReasonLength = 256;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MedalOfferInterceptedEvent>(OnMedalOffered);

        Subs.BuiEvents<UserInterfaceComponent>(MedalAwardKey.Key, subs =>
        {
            subs.Event<MedalAwardGiveReasonMsg>(OnGiveReason);
            subs.Event<MedalAwardCancelMsg>(OnCancel);
            subs.Event<MedalAwardAcceptMsg>(OnAccept);
            subs.Event<MedalAwardDeclineMsg>(OnDecline);
        });
    }

    private void OnMedalOffered(MedalOfferInterceptedEvent ev)
    {
        var awarder = ev.Awarder;
        var recipient = ev.Recipient;

        if (!Exists(awarder) || !Exists(recipient) || awarder == recipient)
            return;

        // One award flow at a time per party.
        if (HasComp<MedalAwardComponent>(awarder) || HasComp<MedalAwardRecipientComponent>(recipient))
            return;

        var award = EnsureComp<MedalAwardComponent>(awarder);
        award.Recipient = recipient;
        award.Item = ev.Item;
        award.RealItem = ev.RealItem;

        EnsureComp<MedalAwardRecipientComponent>(recipient).Awarder = awarder;

        OpenAwarderPrompt(awarder, recipient, GetMedalName(ev.RealItem));
    }

    private void OnGiveReason(Entity<UserInterfaceComponent> ent, ref MedalAwardGiveReasonMsg msg)
    {
        if (msg.Actor != ent.Owner || !TryComp<MedalAwardComponent>(ent, out var award))
            return;

        var reason = msg.Reason.Trim();
        if (reason.Length > MaxReasonLength)
            reason = reason[..MaxReasonLength];

        award.Reason = reason.Length > 0 ? reason : null;

        _ui.CloseUi(ent.Owner, MedalAwardKey.Key);

        var recipient = award.Recipient;
        if (!Exists(recipient))
        {
            FinishAward(ent.Owner, null);
            return;
        }

        var medalName = GetMedalName(award.RealItem);
        var awarderName = _identity.GetIdentityShortInfo(ent.Owner, recipient)
                          ?? Loc.GetString("inferus-medals-unknown");

        // Hand the flow over to the recipient's consent prompt.
        if (!_ui.HasUi(recipient, MedalAwardKey.Key))
            _ui.SetUi(recipient, MedalAwardKey.Key, new InterfaceData("MedalAwardBoundUserInterface"));

        _ui.TryOpenUi(recipient, MedalAwardKey.Key, recipient);
        _ui.SetUiState(recipient, MedalAwardKey.Key, new MedalAwardState
        {
            IsAwarder = false,
            MedalName = medalName,
            OtherPartyName = awarderName,
            GivenReason = award.Reason,
        });
    }

    private void OnCancel(Entity<UserInterfaceComponent> ent, ref MedalAwardCancelMsg msg)
    {
        if (msg.Actor != ent.Owner || !HasComp<MedalAwardComponent>(ent))
            return;

        _popup.PopupEntity(Loc.GetString("inferus-medals-cancelled"), ent, ent);
        FinishAward(ent.Owner, null);
    }

    private void OnAccept(Entity<UserInterfaceComponent> ent, ref MedalAwardAcceptMsg msg)
    {
        if (msg.Actor != ent.Owner || !TryComp<MedalAwardRecipientComponent>(ent, out var pending))
            return;

        var awarder = pending.Awarder;
        if (!Exists(awarder) || !TryComp<MedalAwardComponent>(awarder, out var award))
        {
            RemComp<MedalAwardRecipientComponent>(ent);
            return;
        }

        // The awarder's reason wins; the recipient may only fill in a missing one.
        var reason = award.Reason ?? msg.Reason?.Trim();
        if (reason is { Length: > MaxReasonLength })
            reason = reason[..MaxReasonLength];

        var finalReason = string.IsNullOrWhiteSpace(reason)
            ? Loc.GetString("inferus-medals-reason-na")
            : reason;

        // Transfer the medal to the recipient's hands.
        if (!Exists(award.Item)
            || !TryComp<HandsComponent>(ent, out var hands)
            || !_hands.TryPickup(ent, award.Item, handsComp: hands))
        {
            _popup.PopupEntity(Loc.GetString("inferus-medals-transfer-failed"), ent, ent);
            FinishAward(awarder, ent.Owner);
            return;
        }

        var medalName = GetMedalName(award.RealItem);
        var awarderName = _identity.GetIdentityShortInfo(awarder, ent.Owner)
                          ?? Loc.GetString("inferus-medals-unknown");

        _popup.PopupEntity(
            Loc.GetString("inferus-medals-awarded",
                ("target", Identity.Entity(ent.Owner, EntityManager)),
                ("medal", medalName)),
            awarder,
            awarder);
        _popup.PopupEntity(
            Loc.GetString("inferus-medals-awarded-other",
                ("user", Identity.Entity(awarder, EntityManager)),
                ("medal", medalName)),
            awarder,
            Filter.PvsExcept(awarder, entityManager: EntityManager),
            true);

        AddEmploymentRecord(awarder, awarderName, ent.Owner, medalName, finalReason);

        FinishAward(awarder, ent.Owner);
    }

    private void OnDecline(Entity<UserInterfaceComponent> ent, ref MedalAwardDeclineMsg msg)
    {
        if (msg.Actor != ent.Owner || !TryComp<MedalAwardRecipientComponent>(ent, out var pending))
            return;

        var awarder = pending.Awarder;
        if (Exists(awarder))
        {
            _popup.PopupEntity(
                Loc.GetString("inferus-medals-declined",
                    ("user", Identity.Entity(ent.Owner, EntityManager))),
                awarder,
                awarder);
        }

        FinishAward(awarder, ent.Owner);
    }

    /// <summary>
    /// Writes the employment record entry for the award: title is the medal, involved is the
    /// awarder, and the description carries the reason plus the in-game shift time.
    /// </summary>
    private void AddEmploymentRecord(EntityUid awarder, string awarderName, EntityUid recipient, string medalName, string reason)
    {
        var station = _station.GetOwningStation(recipient);
        if (station is not { } stationUid || !HasComp<CharacterRecordsComponent>(stationUid))
            return;

        foreach (var record in _characterRecords.QueryRecords(stationUid).Values)
        {
            if (record.Owner != recipient)
                continue;

            // Server clock, with the year offset into Inferus' 2426 setting (current year + 400).
            var now = DateTimeOffset.Now;
            var timestamp = $"{now:HH:mm:ss}, {now:MMMM d}, {now.Year + 400}";
            var shiftTime = _ticker.RoundDuration();
            var stationName = MetaData(stationUid).EntityName ?? Loc.GetString("inferus-medals-unknown");

            var title = Loc.GetString("inferus-medals-record-title",
                ("medal", medalName),
                ("timestamp", timestamp));

            var description = string.Join('\n',
                reason,
                Loc.GetString("inferus-medals-record-timestamp",
                    ("timestamp", timestamp),
                    ("shiftTime", $"{shiftTime.Hours:00}:{shiftTime.Minutes:00}:{shiftTime.Seconds:00}")),
                Loc.GetString("inferus-medals-record-station",
                    ("station", stationName),
                    ("shiftNumber", _ticker.RoundId)));

            // No stamps: unlike console-added entries, awards cannot be modified afterwards.
            record.PRecords.EmploymentEntries.Add(
                new PlayerProvidedCharacterRecords.RecordEntry(title, awarderName, description));

            PersistRecords(recipient, record);
            RaiseLocalEvent(stationUid, new CharacterRecordsModifiedEvent());
            return;
        }
    }

    /// <summary>
    /// Mirrors the mutated runtime records back to the recipient's profile slot (same pattern as
    /// the crew record consoles). Best-effort: without a profile backing, the runtime entry still
    /// stands for this round.
    /// </summary>
    private async void PersistRecords(EntityUid recipient, FullCharacterRecords record)
    {
        try
        {
            if (!TryComp<CharacterRecordProfileSlotComponent>(recipient, out var slot)
                || !_prefs.TryGetCachedPreferences(slot.User, out var prefs)
                || !prefs.Characters.TryGetValue(slot.Slot, out var profile))
                return;

            await _prefs.SetProfile(slot.User, slot.Slot, profile.WithCDCharacterRecords(record.PRecords), select: false);
        }
        catch (Exception e)
        {
            Log.Error($"Failed to persist medal record for {ToPrettyString(recipient): recipient}: {e}");
        }
    }

    private void OpenAwarderPrompt(EntityUid awarder, EntityUid recipient, string medalName)
    {
        if (!_ui.HasUi(awarder, MedalAwardKey.Key))
            _ui.SetUi(awarder, MedalAwardKey.Key, new InterfaceData("MedalAwardBoundUserInterface"));

        _ui.TryOpenUi(awarder, MedalAwardKey.Key, awarder);
        _ui.SetUiState(awarder, MedalAwardKey.Key, new MedalAwardState
        {
            IsAwarder = true,
            MedalName = medalName,
            OtherPartyName = _identity.GetIdentityShortInfo(awarder, recipient)
                              ?? Loc.GetString("inferus-medals-unknown"),
        });
    }

    private void FinishAward(EntityUid? awarder, EntityUid? recipient)
    {
        if (awarder is { } a)
        {
            RemComp<MedalAwardComponent>(a);
            _medalAward.ClearOfferState(a);
            _ui.CloseUi(a, MedalAwardKey.Key);
        }

        if (recipient is { } r)
        {
            RemComp<MedalAwardRecipientComponent>(r);
            _ui.CloseUi(r, MedalAwardKey.Key);
        }
    }

    private string GetMedalName(EntityUid medal)
    {
        var meta = EntityManager.GetComponent<MetaDataComponent>(medal);
        var name = meta.EntityPrototype?.Name ?? meta.EntityName;
        return string.IsNullOrEmpty(name) ? Loc.GetString("inferus-medals-unknown") : Loc.GetString(name);
    }
}
