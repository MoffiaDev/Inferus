using System.Threading.Tasks;
using Content.Server.Database;
using Content.Server.Preferences.Managers;
using Content.Shared._Inferus.CCVar;
using Content.Shared._Inferus.Economy;
using Content.Shared._Impstation.PersonalEconomy.Components; // Inferus - scrip economy bridge
using Content.Shared.GameTicking;
using Content.Shared.Mind;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Log;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Server._Inferus.Economy;

/// <summary>
/// Per-character credits balances. Caches one balance per session, resolves it against the
/// session's currently selected character slot, and persists changes to the database
/// </summary>
public sealed partial class CharacterBalanceSystem : EntitySystem
{
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private IServerPreferencesManager _prefs = default!;
    [Dependency] private UserDbDataManager _userDb = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private ILogManager _log = default!;
    [Dependency] private IServerNetManager _net = default!;
    [Dependency] private Content.Server._Impstation.PersonalEconomy.ServerBankingSystem _banking = default!; // Inferus - scrip economy bridge
    [Dependency] private SharedMindSystem _minds = default!;
    [Dependency] private Content.Server.Shuttles.Systems.EmergencyShuttleSystem _shuttles = default!; // Central Command maps for the round-end fund save

    private ISawmill _sawmill = default!;

    private readonly Dictionary<ICommonSession, SessionBalance> _balances = new();
    // Inferus - scrip economy bridge: in-round scrip bank account per session, bound at spawn.
    private readonly Dictionary<ICommonSession, Entity<BankAccountComponent>> _accounts = new();
    // sessions whose round funds were lost at round end (character never made it to
    // Central Command); saves are blocked for them so the rollback sticks.
    private readonly HashSet<ICommonSession> _roundLost = new();
    private readonly HashSet<ICommonSession> _reachedCentcomm = new();

    private float _centcommTimer;
    private float _saveTimer;

    /// <summary>How often dirty balances are flushed to the database, in seconds.</summary>
    private const float SaveInterval = 300f;

    /// <summary>How often the CentComm arrival sweep runs, in seconds.</summary>
    private const float CentcommCheckInterval = 5f;

    public override void Initialize()
    {
        base.Initialize();
        _sawmill = _log.GetSawmill("inferus.economy");
        _userDb.AddOnPlayerDisconnect(OnDisconnect);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ =>
        {
            SaveAllDirty();
            // Inferus - scrip economy bridge: accounts die with the round grid.
            _accounts.Clear();
            // round-end rollback and CentComm arrival flags die with the round too
            _roundLost.Clear();
            _reachedCentcomm.Clear();
            // drop the session caches so every round join reloads from the database
            // (balances persist across rounds) and pays the cryo maintenance fee again.
            _balances.Clear();
        });
        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnPlayerSpawnComplete, before: [typeof(Content.Server._Impstation.PersonalEconomy.ServerBankingSystem)]);
        // round-end fund saving happens while mobs still exist
        SubscribeLocalEvent<RoundEndMessageEvent>(OnRoundEnd);
        _net.RegisterNetMessage<MsgRequestCharacterBalances>(OnLobbyBalanceRequest);
        // Sent back to the client; registering it puts the name in the server's string table.
        _net.RegisterNetMessage<MsgCharacterBalances>();
    }

    #region API

    public bool TryGetBalance(EntityUid actor, out int balance, bool load = true)
    {
        balance = 0;
        if (!_players.TryGetSessionByEntity(actor, out var session))
            return false;
        return TryGetBalance(session, out balance, load);
    }

    /// <summary>
    /// Gets the acting character's balance. Returns false while the balance is not loaded yet
    /// (or the session has no in-game character); with <paramref name="load"/> false the lookup
    /// never triggers an async load and only reports already-cached balances.
    /// </summary>
    public bool TryGetBalance(ICommonSession session, out int balance, bool load = true)
    {
        balance = 0;
        if (session.Status != SessionStatus.InGame)
            return false;

        // Inferus - scrip economy bridge: in-round, the character's scrip bank account is the
        // source of truth for their money; the DB cache only backs the lobby and pre-round state.
        if (TryGetScripAccount(session, out var scripAccount))
        {
            balance = scripAccount.Comp.Balance;
            return true;
        }

        var entry = GetEntry(session);
        if (entry == null)
            return false;

        if (!entry.Loaded)
        {
            if (load)
                EnsureLoading(session, entry);
            return false;
        }

        balance = entry.Balance;
        return true;
    }

    /// <summary>
    /// Inferus - scrip economy bridge: resolves the session's bound in-round scrip bank account.
    /// </summary>
    public bool TryGetScripAccount(ICommonSession session, out Entity<BankAccountComponent> account)
    {
        return _accounts.TryGetValue(session, out account)
            && account.Comp is { }
            && Exists(account.Owner);
    }

    /// <summary>
    /// Adds <paramref name="delta"/> to the character's balance. Never drives it below zero.
    /// </summary>
    public bool TryUpdateBalance(EntityUid actor, int delta)
    {
        if (!_players.TryGetSessionByEntity(actor, out var session))
            return false;
        return TryUpdateBalance(session, delta);
    }

    public bool TryUpdateBalance(ICommonSession session, int delta)
    {
        if (!TryGetBalance(session, out var balance))
            return false;
        return SetBalance(session, balance + delta);
    }

    /// <summary>
    /// Sets the character's balance to an absolute value. Used by admin commands.
    /// </summary>
    public bool TrySetBalance(ICommonSession session, int value)
    {
        if (!TryGetBalance(session, out _))
            return false;
        return SetBalance(session, value);
    }

    #endregion

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _centcommTimer += frameTime;
        if (_centcommTimer >= CentcommCheckInterval)
        {
            _centcommTimer = 0;
            SweepCentcommArrivals();
        }

        _saveTimer += frameTime;
        if (_saveTimer < SaveInterval)
            return;
        _saveTimer = 0;
        SaveAllDirty();
    }

    /// <summary>
    /// flags sessions whose spawned mob - living or a corpse - currently sits on a
    /// Central Command map. Once flagged, the session keeps its earnings at round end wherever
    /// the character ends up afterwards.
    /// </summary>
    private void SweepCentcommArrivals()
    {
        var centcommMaps = _shuttles.GetCentcommMaps();
        if (centcommMaps.Count == 0)
            return;

        foreach (var (session, entry) in _balances)
        {
            if (_reachedCentcomm.Contains(session))
                continue;

            var mob = entry.Mob;
            if (!Exists(mob) || Transform(mob).MapUid is not { } map || !centcommMaps.Contains(map))
                continue;

            _reachedCentcomm.Add(session);
        }
    }

    #region internals

    /// <summary>
    /// Eagerly loads the session's balance when their character spawns so the first purchase
    /// does not race the async database load, binds the player's in-round scrip bank account as
    /// the balance source of truth, and pushes the PIN to the owner's client.
    /// Subscribed BEFORE ServerBankingSystem's own spawn handler so the bridge validates the
    /// spawn PDA's card (and mints a fresh owned account) first.
    /// </summary>
    private void OnPlayerSpawnComplete(PlayerSpawnCompleteEvent args)
    {
        // link the PDA's blank bank card to an account first, then bind that account
        // as the in-round source of truth for the character's balance. Binding happens before
        // the balance load starts so the async load seeds the bound account (an unseeded account
        // would later be persisted back as a zero balance).
        ICommonSession? session = null;
        if (_players.TryGetSessionByEntity(args.Mob, out var spawnSession))
        {
            session = spawnSession;
            var accountName = _minds.GetCharacterName(spawnSession.UserId) ?? spawnSession.Name;
            _banking.EnsureBankCardAccount(args.Mob, spawnSession.UserId, accountName);
            if (_banking.TryGetPlayerScripAccount(args.Mob, out var account))
            {
                _accounts[spawnSession] = account;
                _banking.SendPinToOwner(account, spawnSession);
            }
        }

        if (GetEntry(args.Player) is { } loadEntry)
            EnsureLoading(args.Player, loadEntry);

        // remember the spawned mob so OnRoundEnd can tell who made it to Central Command
        if (session is { } roundSession && _balances.TryGetValue(roundSession, out var spawnEntry))
            spawnEntry.Mob = args.Mob;
    }

    /// <summary>
    /// round-end fund saving. Characters who made it to Central Command at any point this round
    /// - dead or alive, even only briefly - keep the round's funds; the live scrip account is
    /// persisted for them. Everyone else loses the round's earnings: the database is rolled back
    /// to the round-start snapshot and further saves are blocked. Only the character's own linked
    /// card account counts - an account owned by a different player is never saved or rolled back
    /// through this character.
    /// </summary>
    private void OnRoundEnd(RoundEndMessageEvent args)
    {
        var centcommMaps = _shuttles.GetCentcommMaps();

        foreach (var (session, entry) in _balances)
        {
            if (!entry.Loaded)
                continue;

            // own-card guard: the bound account must belong to this character, so a stray or
            // stolen card can never carry its account through the round-end save
            if (!_accounts.TryGetValue(session, out var account) || account.Comp is not { } comp
                || comp.OwnerUserId != session.UserId)
                continue;

            // made it to CentComm at least once this round (periodic sweep), or sits on a CentComm
            // map right now (e.g. arrived just before round end). Dead or alive: the tracked mob is
            // the corpse when the character died.
            if (_reachedCentcomm.Contains(session)
                || (Exists(entry.Mob) && Transform(entry.Mob).MapUid is { } map
                    && centcommMaps.Contains(map)))
            {
                // made it to Central Command: persist the round's funds
                SaveEntry(session, entry, force: true);
                continue;
            }

            // never made it: roll the database back to the round-start snapshot and block further
            // saves (disconnect, periodic flush) from re-pulling the account into the database.
            _roundLost.Add(session);
            if (entry.ProfileId is { } pid)
            {
                entry.Dirty = false;
                _ = SaveAsync(pid, entry.RoundStartBalance);
            }
        }
    }

    /// <summary>
    /// Answers the lobby's balance request with every saved character slot's balance. Characters
    /// without a stored balance show the configured starting balance, matching what their first
    /// in-game load will give them.
    /// </summary>
    private async void OnLobbyBalanceRequest(MsgRequestCharacterBalances message)
    {
        var userId = message.MsgChannel.UserId;
        if (!_prefs.TryGetCachedPreferences(userId, out var prefs))
            return;

        var balances = new Dictionary<int, int>();
        foreach (var (slot, _) in prefs.Characters)
        {
            var balance = _cfg.GetCVar(InferusCCVars.EconomyStartingBalance);

            if (await _db.GetCharacterProfileIdAsync(userId, slot) is { } profileId)
            {
                if (await _db.GetCharacterBalanceAsync(profileId) is { } stored)
                    balance = stored;
            }

            balances[slot] = balance;
        }

        _net.ServerSendMessage(new MsgCharacterBalances { Balances = balances }, message.MsgChannel);
    }

    private bool SetBalance(ICommonSession session, int value)
    {
        var entry = GetEntry(session);
        if (entry == null)
            return false;

        if (value < 0)
        {
            _sawmill.Warning($"Attempted to set a negative credits balance for {session.Name}; clamping to 0.");
            value = 0;
        }

        // Inferus - scrip economy bridge: keep the live scrip account in sync; it is the
        // balance everything in-round reads and charges against. The account is written even
        // when the DB cache hasn't loaded yet - the old !entry.Loaded guard made the economy
        // commands fail right after spawn (while the async load was still in flight), since the
        // bound account is the in-round source of truth and does not depend on the load.
        if (TryGetScripAccount(session, out var account))
        {
            account.Comp.Balance = value;
            Dirty(account.Owner, account.Comp);
        }

        if (entry.Loaded && entry.Balance == value)
            return true;

        entry.Balance = value;
        entry.Dirty = true;
        if (!entry.Loaded)
        {
            // The load hasn't resolved yet: remember that the balance was set out-of-band so
            // LoadAsync keeps this value instead of seeding the stale database balance over it.
            entry.Overridden = true;
        }
        return true;
    }

    /// <summary>
    /// Returns the session's cache entry, resetting it first if the player switched character slot.
    /// </summary>
    private SessionBalance? GetEntry(ICommonSession session)
    {
        if (session.Status != SessionStatus.InGame)
            return null;

        if (_balances.TryGetValue(session, out var existing))
        {
            var slot = GetSelectedSlot(session);
            if (slot != existing.Slot || existing.ProfileId == null && existing.Loaded)
            {
                // Character slot changed (or the character vanished): flush what we had and start over.
                SaveEntry(session, existing);
                existing.Slot = slot;
                existing.ProfileId = null;
                existing.Balance = 0;
                existing.Loaded = false;
                existing.Loading = false;
                existing.Dirty = false;
                existing.Overridden = false;
            }
            return existing;
        }

        var entry = new SessionBalance { Slot = GetSelectedSlot(session) };
        _balances[session] = entry;
        return entry;
    }

    private int GetSelectedSlot(ICommonSession session)
    {
        // No preferences cached (yet); slot 0 is the fallback the spawner uses too.
        return _prefs.TryGetCachedPreferences(session.UserId, out var prefs)
            ? prefs.SelectedCharacterIndex
            : 0;
    }

    private void EnsureLoading(ICommonSession session, SessionBalance entry)
    {
        if (entry.Loading || entry.Loaded)
            return;

        entry.Loading = true;
        _ = LoadAsync(session, entry);
    }

    private async Task LoadAsync(ICommonSession session, SessionBalance entry)
    {
        try
        {
            entry.Slot = GetSelectedSlot(session);
            var slot = entry.Slot;
            var profileId = await _db.GetCharacterProfileIdAsync(session.UserId, slot);

            // The character slot changed mid-load: drop this result, the fresh entry reloads.
            if (entry.Slot != slot)
                return;

            entry.ProfileId = profileId;

            if (entry.Overridden)
            {
                // Inferus: an admin command set the balance before this load resolved (see
                // SetBalance). Keep that value instead of the database's, skip the cryo fee, and
                // let the normal dirty flush persist it. The profile id is still resolved above so
                // the override can be saved.
                entry.Loaded = true;
                entry.RoundStartBalance = entry.Balance;
            }
            else
            {
                // Inferus - brand-new characters get the full configured starting balance and are exempt from the cryo fee
                var isNewCharacter = false;

                if (profileId is not { } pid)
                {
                    // No character saved in this slot yet
                    entry.Balance = _cfg.GetCVar(InferusCCVars.EconomyStartingBalance);
                    isNewCharacter = true;
                }
                else if (await _db.GetCharacterBalanceAsync(pid) is { } stored)
                {
                    entry.Balance = stored;
                }
                else
                {
                    entry.Balance = _cfg.GetCVar(InferusCCVars.EconomyStartingBalance);
                    await _db.SetCharacterBalanceAsync(pid, entry.Balance);
                    isNewCharacter = true;
                }

                entry.Loaded = true;

                // cryogenic storage maintenance fee - charged once per round join for characters
                // with a stored balance, right when it loads, so it persists to the database and
                // seeds the round's scrip account already reduced. New characters are exempt (see
                // above): the fee is for characters coming back out of cryo storage, not for a
                // character's first round.
                var maintenanceFee = _cfg.GetCVar(InferusCCVars.EconomyCryoMaintenanceFee);
                if (!isNewCharacter && maintenanceFee > 0 && entry.Balance > 0)
                {
                    entry.Balance = Math.Max(0, entry.Balance - maintenanceFee);
                    entry.Dirty = true;
                }

                // snapshot the round-start balance; round end rolls back to it when the
                // character never made it to Central Command.
                entry.RoundStartBalance = entry.Balance;
            }

            // Inferus - scrip economy bridge: seed the round's scrip account with the character's
            // saved balance so money carries across rounds.
            if (_accounts.TryGetValue(session, out var account) && account.Comp is { } comp && Exists(account.Owner))
            {
                comp.Balance = entry.Balance;
                Dirty(account.Owner, comp);
            }
        }
        catch (Exception e)
        {
            _sawmill.Error($"Failed to load credits balance for {session.Name}: {e}");
        }
        finally
        {
            entry.Loading = false;
        }
    }

    // Inferus: disconnecting has no effect on earnings - the purge carries the character's
    // funds over to their next round exactly as they were.
    private void OnDisconnect(ICommonSession session)
    {
        PurgeSessionAccount(session);
    }

    /// <summary>
    /// deletes the session's in-round bank account entity and resolves their cached
    /// balance against the database. Idempotent: repeated calls are no-ops once purged. By
    /// default the character's funds carry over to the next round exactly as they were
    /// (disconnect has no effect on earnings); with <paramref name="forfeit"/> true the round's
    /// earnings are instead lost: the database is rolled back to the round-start snapshot and
    /// further saves for the session are blocked so the rollback sticks (cryo forfeit).
    /// </summary>
    private void PurgeSessionAccount(ICommonSession session, bool forfeit = false)
    {
        var account = _accounts.GetValueOrDefault(session);
        if (_balances.Remove(session, out var entry))
        {
            if (forfeit && !_roundLost.Contains(session))
            {
                _roundLost.Add(session);
                if (entry.Loaded && entry.ProfileId is { } pid)
                {
                    entry.Dirty = false;
                    _ = SaveAsync(pid, entry.RoundStartBalance);
                }
            }
            else
                SaveEntry(session, entry, force: true);
        }
        _accounts.Remove(session);
        if (account is { } acc && acc.Comp is { } && Exists(acc.Owner))
            QueueDel(acc.Owner);
    }

    /// <summary>
    /// called when a character enters cryogenic storage
    /// (CryostorageSystem.HandleEnterCryostorage). Leaving through cryo does not disconnect
    /// the session, so OnDisconnect never fires and the account would linger in the account
    /// management console listing forever. Entering cryo forfeits the round's money: the
    /// database is rolled back to the round-start snapshot and further saves are blocked (the
    /// cryo maintenance fee is still deducted on their next round join, when the balance loads).
    /// </summary>
    public void RemoveAccountForCryostorage(EntityUid mob)
    {
        if (_players.TryGetSessionByEntity(mob, out var session))
            PurgeSessionAccount(session, forfeit: true);
    }

    private void SaveAllDirty()
    {
        foreach (var (session, entry) in _balances)
        {
            if (entry.Dirty)
                SaveEntry(session, entry);
        }
    }

    private void SaveEntry(ICommonSession session, SessionBalance entry, bool force = false)
    {
        // this character's round funds were lost at round end; never re-pull the account
        // or rewrite the rollback.
        if (_roundLost.Contains(session))
            return;

        // Inferus - scrip economy bridge: pull the live scrip account balance into the cache so
        // what gets persisted is what the character actually ended the round with.
        if (TryGetScripAccount(session, out var account) && entry.Loaded)
        {
            entry.Balance = account.Comp.Balance;
            entry.Dirty = true;
        }

        if (!entry.Loaded || entry.ProfileId is not { } pid)
            return;
        if (!force && !entry.Dirty)
            return;

        entry.Dirty = false;
        var balance = entry.Balance;
        _ = SaveAsync(pid, balance);
    }

    private async Task SaveAsync(int profileId, int balance)
    {
        try
        {
            await _db.SetCharacterBalanceAsync(profileId, balance);
        }
        catch (Exception e)
        {
            _sawmill.Error($"Failed to save credits balance for profile {profileId}: {e}");
        }
    }

    private sealed class SessionBalance
    {
        public int Slot;
        public int? ProfileId;
        public int Balance;
        public bool Loaded;
        public bool Loading;
        public bool Dirty;
        // the character's mob at spawn, so round end can tell who made it to Central Command
        public EntityUid Mob;
        // balance at round start (after the cryo fee), used to roll back the round's
        // funds when the character never made it to Central Command
        public int RoundStartBalance;
        // Inferus: true when SetBalance ran before the async load resolved (admin command);
        // LoadAsync honors that value instead of seeding the database balance over it.
        public bool Overridden;
    }

    #endregion
}
