// Inferus - crew record editing: lets the Cosmatic Drift record consoles (medical, security, station,
// and the admin ghost console) add and edit character record entries. Entries added through a console
// are stamped with the current round (shift) and the editor's identity, and can only be modified
// during the shift they were added in. Changes are mirrored back to the character's profile slot so
// they persist across rounds.
using Content.Server._CD.Records;
using Content.Server._CD.Records.Consoles;
using Content.Server.GameTicking;
using Content.Server.Preferences.Managers;
using Content.Server.Station.Systems;
using Content.Shared._CD.Records;
using Content.Shared._Inferus.Records;
using Content.Shared.Access.Systems;
using Content.Shared.GameTicking;
using Content.Shared.IdentityManagement;
using Content.Shared.Popups;
using Robust.Shared.Player;

namespace Content.Server._Inferus.Records;

public sealed partial class CharacterRecordConsoleEditingSystem : EntitySystem
{
    [Dependency] private AccessReaderSystem _access = default!;
    [Dependency] private CharacterRecordsSystem _characterRecords = default!;
    [Dependency] private IdentitySystem _identity = default!;
    [Dependency] private IServerPreferencesManager _prefs = default!;
    [Dependency] private ServerGameTicker _ticker = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private ServerStationSystem _station = default!;

    public override void Initialize()
    {
        base.Initialize();

        // Mirror the ConsentSystem: remember which profile slot each spawned mob came from.
        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnPlayerSpawnComplete);

        Subs.BuiEvents<CharacterRecordConsoleComponent>(CharacterRecordConsoleKey.Key, subs =>
        {
            subs.Event<CharacterRecordEntryAddMsg>(OnEntryAdd);
            subs.Event<CharacterRecordEntryEditMsg>(OnEntryEdit);
        });
    }

    private void OnPlayerSpawnComplete(PlayerSpawnCompleteEvent ev)
    {
        if (!_prefs.TryGetCachedPreferences(ev.Player.UserId, out var prefs))
            return;

        foreach (var (slot, profile) in prefs.Characters)
        {
            if (!ReferenceEquals(profile, ev.Profile) && !profile.MemberwiseEquals(ev.Profile))
                continue;

            var comp = EnsureComp<CharacterRecordProfileSlotComponent>(ev.Mob);
            comp.User = ev.Player.UserId;
            comp.Slot = slot;
            return;
        }
    }

    private void OnEntryAdd(Entity<CharacterRecordConsoleComponent> ent, ref CharacterRecordEntryAddMsg msg)
    {
        if (ent.Comp.SelectedIndex is not uint recordKey)
        {
            DenyActor(ent, msg.Actor, "inferus-crew-records-no-selection");
            return;
        }

        if (!TryGetEntries(ent, msg.Actor, recordKey, ent.Comp.ConsoleType, msg.Category, out var entries))
            return;

        if (!TryValidateContent(msg.Title, msg.Involved, msg.Description, out var title, out var involved, out var description))
        {
            DenyActor(ent, msg.Actor, "inferus-crew-records-invalid");
            return;
        }

        // Stamp the entry with the editor and the current shift before it goes in.
        entries.Add(new PlayerProvidedCharacterRecords.RecordEntry(
            title, involved, description,
            GetEditorName(msg.Actor, ent),
            _ticker.RoundId));

        PersistAndRefresh(ent);
    }

    private void OnEntryEdit(Entity<CharacterRecordConsoleComponent> ent, ref CharacterRecordEntryEditMsg msg)
    {
        if (ent.Comp.SelectedIndex is not uint recordKey)
        {
            DenyActor(ent, msg.Actor, "inferus-crew-records-no-selection");
            return;
        }

        if (!TryGetEntries(ent, msg.Actor, recordKey, ent.Comp.ConsoleType, msg.Category, out var entries))
            return;

        if (msg.EntryIndex < 0 || msg.EntryIndex >= entries.Count)
        {
            DenyActor(ent, msg.Actor, "inferus-crew-records-invalid");
            return;
        }

        var entry = entries[msg.EntryIndex];

        // Inferus rule: only entries added during the current shift can be modified.
        if (entry.AddedRoundId <= 0 || entry.AddedRoundId != _ticker.RoundId)
        {
            DenyActor(ent, msg.Actor, "inferus-crew-records-shift-locked");
            return;
        }

        if (!TryValidateContent(msg.Title, msg.Involved, msg.Description, out var title, out var involved, out var description))
        {
            DenyActor(ent, msg.Actor, "inferus-crew-records-invalid");
            return;
        }

        // Replace the content but keep the original stamps: the entry was still added by whoever wrote it,
        // during the shift it was written in.
        entries[msg.EntryIndex] = new PlayerProvidedCharacterRecords.RecordEntry(
            title, involved, description,
            entry.AddedBy,
            entry.AddedRoundId);

        PersistAndRefresh(ent);
    }

    /// <summary>
    /// Validates the actor's console access and resolves the entry list the message may modify.
    /// The category follows the console type; only the admin console honors the client's chosen tab.
    /// </summary>
    private bool TryGetEntries(Entity<CharacterRecordConsoleComponent> ent, EntityUid actor, uint recordKey,
        RecordConsoleType consoleType, RecordConsoleType requestedCategory,
        out List<PlayerProvidedCharacterRecords.RecordEntry> entries)
    {
        entries = new List<PlayerProvidedCharacterRecords.RecordEntry>();

        // Mirror the criminal records console's access check.
        if (!HasComp<ActorComponent>(actor) || !_access.IsAllowed(actor, ent))
        {
            DenyActor(ent, actor, "inferus-crew-records-denied");
            return false;
        }

        var station = _station.GetOwningStation(ent);
        if (station is not { } stationUid || !HasComp<CharacterRecordsComponent>(stationUid))
        {
            // The console is not tied to a live record datastore (e.g., off-station consoles).
            DenyActor(ent, actor, "inferus-crew-records-invalid");
            return false;
        }

        if (!_characterRecords.QueryRecords(stationUid).TryGetValue(recordKey, out var record)
            || record.Owner is not { })
        {
            DenyActor(ent, actor, "inferus-crew-records-invalid");
            return false;
        }

        var category = consoleType == RecordConsoleType.Admin ? requestedCategory : consoleType;
        switch (category)
        {
            case RecordConsoleType.Security:
                entries = record.PRecords.SecurityEntries;
                break;
            case RecordConsoleType.Medical:
                entries = record.PRecords.MedicalEntries;
                break;
            case RecordConsoleType.Employment:
                entries = record.PRecords.EmploymentEntries;
                break;
            case RecordConsoleType.Admin:
                entries = record.PRecords.AdminEntries;
                break;
            default:
                DenyActor(ent, actor, "inferus-crew-records-invalid");
                return false;
        }

        return true;
    }

    /// <summary>
    /// Trims and validates the entry contents, enforcing the same limits the edit popup applies.
    /// </summary>
    private static bool TryValidateContent(string title, string involved, string description,
        out string trimmedTitle, out string trimmedInvolved, out string trimmedDescription)
    {
        trimmedTitle = title.Trim();
        trimmedInvolved = involved.Trim();
        trimmedDescription = description.Trim();

        if (string.IsNullOrWhiteSpace(trimmedTitle)
            || string.IsNullOrWhiteSpace(trimmedInvolved)
            || string.IsNullOrWhiteSpace(trimmedDescription))
            return false;

        if (trimmedTitle.Length > PlayerProvidedCharacterRecords.TextMedLen
            || trimmedInvolved.Length > PlayerProvidedCharacterRecords.TextMedLen
            || trimmedDescription.Length > PlayerProvidedCharacterRecords.TextVeryLargeLen)
            return false;

        return true;
    }

    private string GetEditorName(EntityUid actor, EntityUid console)
        => _identity.GetIdentityShortInfo(actor, console)
           ?? Loc.GetString("inferus-crew-records-unknown-editor");

    private void DenyActor(Entity<CharacterRecordConsoleComponent> ent, EntityUid actor, string key)
    {
        if (!HasComp<ActorComponent>(actor))
            return;

        _popup.PopupEntity(Loc.GetString(key), ent, actor);
    }

    /// <summary>
    /// Refreshes the console UI and persists the mutated runtime records back to the character's
    /// profile slot, so the entries survive the shift. Best-effort: without a profile backing the
    /// runtime edit still stands for this round.
    /// </summary>
    private async void PersistAndRefresh(Entity<CharacterRecordConsoleComponent> ent)
    {
        // The CD console system listens for this to push a refreshed state.
        RaiseLocalEvent(ent, new CharacterRecordsModifiedEvent());

        try
        {
            var station = _station.GetOwningStation(ent);
            if (station is not { } stationUid)
                return;

            if (ent.Comp.SelectedIndex is not uint recordKey
                || !_characterRecords.QueryRecords(stationUid).TryGetValue(recordKey, out var record)
                || record.Owner is not { } owner)
                return;

            if (!TryComp<CharacterRecordProfileSlotComponent>(owner, out var slot)
                || !_prefs.TryGetCachedPreferences(slot.User, out var prefs)
                || !prefs.Characters.TryGetValue(slot.Slot, out var profile))
                return;

            await _prefs.SetProfile(slot.User, slot.Slot, profile.WithCDCharacterRecords(record.PRecords), select: false);
        }
        catch (Exception e)
        {
            Log.Error($"Failed to persist crew record edit from console {ToPrettyString(ent): console}: {e}");
        }
    }
}