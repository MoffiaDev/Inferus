using Content.Client.Lobby;
using Content.Shared._Inferus.Economy;
using Robust.Shared.Network;

namespace Content.Client._Inferus.Economy;

/// <summary>
/// Fetches the player's per-character credit balances from the server while in the lobby and
/// caches them for the character list. A manager rather than a system: client net message
/// registrations must survive entity manager restarts, so this initializes once at startup.
/// </summary>
public sealed partial class InferusLobbyBalanceManager
{
    [Dependency] private IClientPreferencesManager _prefs = default!;
    [Dependency] private IClientNetManager _net = default!;

    /// <summary>Fired when a fresh set of balances arrived.</summary>
    public event Action? Updated;

    private readonly Dictionary<int, int> _balances = new();

    public void Initialize()
    {
        _net.RegisterNetMessage<MsgCharacterBalances>(OnBalancesMessage);
        _prefs.OnServerDataLoaded += RequestBalances;
    }

    /// <summary>The cached balance of a character slot; zero when unknown.</summary>
    public int BalanceFor(int slot) => _balances.GetValueOrDefault(slot);

    private void RequestBalances() => _net.ClientSendMessage(new MsgRequestCharacterBalances());

    private void OnBalancesMessage(MsgCharacterBalances msg)
    {
        _balances.Clear();
        foreach (var (slot, balance) in msg.Balances)
            _balances[slot] = balance;

        Updated?.Invoke();
    }
}