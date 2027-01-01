using Content.Server.EUI;
using Content.Shared.Administration;
using Content.Shared.Ghost.Components;
using JetBrains.Annotations;
using Robust.Shared.Configuration;
using Robust.Shared.Console;
using Robust.Shared.Player;
using Robust.Shared.Network;
using Robust.Shared.Timing;
using Content.Server.RoundEnd;
using Content.Server.GameTicking;
using Content.Shared._Starlight.CCVar;
using Content.Shared.GameTicking;

namespace Content.Server._Starlight.NewLife;

/// <summary>
/// tracks how many "new lives" each player has left in a round, which character
/// slots they have already spawned with, and when they last ghosted (the new-life cooldown).
/// Ghosts use the new-life window (or the "newlife" command) to pick another unused character.
/// </summary>
[UsedImplicitly]
public sealed partial class NewLifeSystem : EntitySystem
{
    [Dependency] private EuiManager _euiManager = default!;
    [Dependency] private GameTicker _gameTicker = default!;
    [Dependency] private IConfigurationManager _configuration = default!;
    [Dependency] private IGameTiming _timing = default!;

    private readonly Dictionary<ICommonSession, NewLifeEui> _openUis = [];
    private readonly Dictionary<NetUserId, HashSet<int>> _roundCharactersUsed = [];
    private readonly Dictionary<NetUserId, int> _newLifesLeft = [];
    private readonly Dictionary<NetUserId, TimeSpan> _lastGhostTime = [];
    private int _maxNewLifes = 5;
    private TimeSpan _cooldown;
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<RoundEndSystemChangedEvent>(ClearRoundCharacterUsed);
        //cvar for max new lifes
        _configuration.OnValueChanged(StarlightCCVars.MaxNewLifes, UpdateMaxNewLifes, true);
        _configuration.OnValueChanged(StarlightCCVars.NewLifeGhostCooldown, UpdateCooldown, true);
    }

    private void UpdateMaxNewLifes(int value)
    {
        _maxNewLifes = value;
        //update all open uis
        UpdateAllEui();
    }

    private void UpdateCooldown(int value)
    {
        _cooldown = TimeSpan.FromSeconds(value);
        //update all open uis
        UpdateAllEui();
    }

    public override void Shutdown()
        => base.Shutdown();

    /// <summary>
    /// Clears the round's used-slot, lives, and ghost-time tracking when returning to the
    /// pre-round lobby (a new round means fresh lives for everyone).
    /// </summary>
    public void ClearRoundCharacterUsed(RoundEndSystemChangedEvent _)
    {
        if (_gameTicker.RunLevel == GameRunLevel.PreRoundLobby)
        {
            _roundCharactersUsed.Clear();
            _newLifesLeft.Clear();
            _lastGhostTime.Clear();
        }
    }

    /// <summary>
    /// Opens the new-life EUI window for a ghost session, showing their used slots, remaining
    /// lives, and cooldown state. Re-opening closes the previous window first.
    /// </summary>
    public void OpenEui(ICommonSession session)
    {
        if (session.AttachedEntity is not { Valid: true } attached ||
            !HasComp<GhostComponent>(attached))
            return;

        if (_openUis.ContainsKey(session))
            CloseEui(session);

        var usedSlots = _roundCharactersUsed.TryGetValue(session.UserId, out var slots) ? slots : [];
        var remainingLives = _newLifesLeft.TryGetValue(session.UserId, out var remaining) ? remaining : _maxNewLifes;
        var lastGhostTime = _lastGhostTime.TryGetValue(session.UserId, out var last) ? last : TimeSpan.Zero;
        var eui = _openUis[session] = new NewLifeEui(usedSlots, remainingLives, _maxNewLifes, lastGhostTime, _cooldown);

        _euiManager.OpenEui(eui, session);
        eui.StateDirty();
    }
    /// <summary>
    /// Closes and forgets the new-life EUI window for a session (called when the client closes it).
    /// </summary>
    public void CloseEui(ICommonSession session)
    {
        if (!_openUis.ContainsKey(session))
            return;

        _openUis.Remove(session, out var eui);

        eui?.Close();
    }
    /// <summary>
    /// Marks every open new-life window as dirty so clients refresh lives/cooldown/slot state.
    /// </summary>
    public void UpdateAllEui()
    {
        foreach (var eui in _openUis.Values)
        {
            eui.StateDirty();
        }
    }

    public override void Update(float frameTime)
        => base.Update(frameTime);

    /// <summary>
    /// Records the moment a player's character ghosted; the new-life cooldown counts from here.
    /// Called from GhostSystem after a successful ghost.
    /// </summary>
    public void SaveGhostTime(NetUserId userId, TimeSpan time)
    {
        if (_lastGhostTime.ContainsKey(userId))
            _lastGhostTime[userId] = time;
        else
            _lastGhostTime.Add(userId, time);
    }

    /// <summary>
    /// Marks a character slot as used this round and spends one life. Called from the game
    /// ticker right before a character spawns. Slot -1 (randomized characters that aren't in
    /// the player's preferences) still consumes a life.
    /// </summary>
    internal void SaveCharacterToUsed(NetUserId userId, int slot)
    {
        if (_roundCharactersUsed.TryGetValue(userId, out var characters))
            characters.Add(slot);
        else
            _roundCharactersUsed.Add(userId, [slot]);

        //subtract from remaining slots
        if (_newLifesLeft.TryGetValue(userId, out var remaining))
        {
            remaining--;
            _newLifesLeft[userId] = remaining;
        }
        else
        {
            _newLifesLeft.Add(userId, _maxNewLifes - 1);
        }
    }
    /// <summary>
    /// Whether the player has not already spawned with this character slot this round.
    /// </summary>
    internal bool SlotIsAvailable(NetUserId userId, int slot)
        => (!_roundCharactersUsed.TryGetValue(userId, out var characters))
        || !characters.Contains(slot);

    /// <summary>
    /// Server-side check that an in-game player may take a new life with the given character slot:
    /// they must be a ghost, have lives left, be off cooldown and pick an unused slot.
    /// </summary>
    internal bool CanTakeNewLife(ICommonSession session, int slot, out string reason)
    {
        if (session.AttachedEntity is not { Valid: true } attached || !HasComp<GhostComponent>(attached))
        {
            reason = "not a ghost";
            return false;
        }

        var remaining = _newLifesLeft.TryGetValue(session.UserId, out var left) ? left : _maxNewLifes;
        if (remaining <= 0)
        {
            reason = "no new lives left";
            return false;
        }

        if (_lastGhostTime.TryGetValue(session.UserId, out var last) && last + _cooldown > _timing.CurTime)
        {
            reason = "new life on cooldown";
            return false;
        }

        if (!SlotIsAvailable(session.UserId, slot))
        {
            reason = "character slot already used this round";
            return false;
        }

        reason = string.Empty;
        return true;
    }
}

/// <summary>
/// the "newlife" console command, which ghosts use to open the new-life window.
/// The ghost GUI's New Life button runs this command remotely.
/// </summary>
[AnyCommand]
public sealed partial class NewLife : IConsoleCommand
{
    [Dependency] private IEntityManager _e = default!;

    public string Command => "newlife";
    public string Description => "Opens the new life request window.";
    public string Help => $"{Command}";
    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (shell.Player != null)
            _e.System<NewLifeSystem>().OpenEui(shell.Player);
        else
            shell.WriteLine("You can only open the new life UI on a client.");
    }
}
