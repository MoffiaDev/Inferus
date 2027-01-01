using Content.Server._Impstation.PersonalEconomy; // Inferus - PayrollSystem for economy_payday
using Content.Server._Inferus.Economy;
using Content.Server.Administration;
using Content.Shared.Administration;
using Robust.Server.Player;
using Robust.Shared.Console;
using Robust.Shared.GameObjects;

namespace Content.Server._Inferus.Economy;

/// <summary>
/// Gives credits to a player's current character.
/// </summary>
[AdminCommand(AdminFlags.Server)]
public sealed partial class EconomyGiveCommand : IConsoleCommand
{
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private IEntitySystemManager _sysManager = default!;

    public string Command => "economy_give";
    public string Description => Loc.GetString("cmd-economy-give-desc");
    public string Help => Loc.GetString("cmd-economy-give-help", ("command", Command));

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 2)
        {
            shell.WriteError(Loc.GetString("cmd-economy-give-help", ("command", Command)));
            return;
        }

        if (!int.TryParse(args[1], out var amount) || amount <= 0)
        {
            shell.WriteError(Loc.GetString("cmd-economy-invalid-amount"));
            return;
        }

        if (!_players.TryGetSessionByUsername(args[0], out var player))
        {
            shell.WriteError(Loc.GetString("parse-session-fail", ("username", args[0])));
            return;
        }

        if (_sysManager.GetEntitySystem<CharacterBalanceSystem>().TryUpdateBalance(player, amount))
            shell.WriteLine(Loc.GetString("cmd-economy-give-success", ("username", args[0]), ("amount", amount)));
        else
            shell.WriteError(Loc.GetString("cmd-economy-not-in-game", ("username", args[0])));
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        if (args.Length == 1)
            return CompletionResult.FromHintOptions(CompletionHelper.SessionNames(),
                Loc.GetString("cmd-economy-arg-user"));

        if (args.Length == 2)
            return CompletionResult.FromHint(Loc.GetString("cmd-economy-arg-amount"));

        return CompletionResult.Empty;
    }
}

/// <summary>
/// Inferus: pays the target player's current character their salary immediately, skipping the
/// wait until the next scheduled payroll cycle.
/// </summary>
[AdminCommand(AdminFlags.Server)]
public sealed partial class EconomyPaydayCommand : IConsoleCommand
{
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private IEntitySystemManager _sysManager = default!;

    public string Command => "economy_payday";
    public string Description => Loc.GetString("cmd-economy-payday-desc");
    public string Help => Loc.GetString("cmd-economy-payday-help", ("command", Command));

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 1)
        {
            shell.WriteError(Loc.GetString("cmd-economy-payday-help", ("command", Command)));
            return;
        }

        if (!_players.TryGetSessionByUsername(args[0], out var player))
        {
            shell.WriteError(Loc.GetString("parse-session-fail", ("username", args[0])));
            return;
        }

        // resolve the character's bound in-round scrip account; fails for players who never
        // spawned or have no programmed card
        if (!_sysManager.GetEntitySystem<CharacterBalanceSystem>().TryGetScripAccount(player, out var account))
        {
            shell.WriteError(Loc.GetString("cmd-economy-not-in-game", ("username", args[0])));
            return;
        }

        var payroll = _sysManager.GetEntitySystem<PayrollSystem>();
        if (payroll.TryPaySalaryNow(account, out var result, out var reason))
        {
            shell.WriteLine(Loc.GetString("cmd-economy-payday-success", ("username", args[0])));
            return;
        }

        shell.WriteError(result switch
        {
            PaydayResult.Withheld => Loc.GetString("cmd-economy-payday-withheld", ("username", args[0]), ("reason", reason)),
            PaydayResult.NoSalary => Loc.GetString("cmd-economy-payday-no-salary", ("username", args[0])),
            PaydayResult.AlreadyPaid => Loc.GetString("cmd-economy-payday-already-paid", ("username", args[0])),
            PaydayResult.NoStation => Loc.GetString("cmd-economy-payday-no-station", ("username", args[0])),
            PaydayResult.NoFunds => Loc.GetString("cmd-economy-payday-no-funds", ("username", args[0])),
            _ => Loc.GetString("cmd-economy-payday-failed", ("username", args[0])),
        });
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        if (args.Length == 1)
            return CompletionResult.FromHintOptions(CompletionHelper.SessionNames(),
                Loc.GetString("cmd-economy-arg-user"));

        return CompletionResult.Empty;
    }
}

/// <summary>
/// Sets a player's current character credits balance to an exact value.
/// </summary>
[AdminCommand(AdminFlags.Server)]
public sealed partial class EconomySetBalanceCommand : IConsoleCommand
{
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private IEntitySystemManager _sysManager = default!;

    public string Command => "economy_setbalance";
    public string Description => Loc.GetString("cmd-economy-setbalance-desc");
    public string Help => Loc.GetString("cmd-economy-setbalance-help", ("command", Command));

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 2)
        {
            shell.WriteError(Loc.GetString("cmd-economy-setbalance-help", ("command", Command)));
            return;
        }

        if (!int.TryParse(args[1], out var amount) || amount < 0)
        {
            shell.WriteError(Loc.GetString("cmd-economy-invalid-amount"));
            return;
        }

        if (!_players.TryGetSessionByUsername(args[0], out var player))
        {
            shell.WriteError(Loc.GetString("parse-session-fail", ("username", args[0])));
            return;
        }

        if (_sysManager.GetEntitySystem<CharacterBalanceSystem>().TrySetBalance(player, amount))
            shell.WriteLine(Loc.GetString("cmd-economy-setbalance-success", ("username", args[0]), ("amount", amount)));
        else
            shell.WriteError(Loc.GetString("cmd-economy-not-in-game", ("username", args[0])));
    }

    public CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        if (args.Length == 1)
            return CompletionResult.FromHintOptions(CompletionHelper.SessionNames(),
                Loc.GetString("cmd-economy-arg-user"));

        if (args.Length == 2)
            return CompletionResult.FromHint(Loc.GetString("cmd-economy-arg-amount"));

        return CompletionResult.Empty;
    }
}