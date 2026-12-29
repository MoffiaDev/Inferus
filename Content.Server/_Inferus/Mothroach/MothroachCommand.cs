using Content.Server.Chat.Managers;
using Content.Shared.Administration;
using Content.Shared._Inferus.Mothroach;
using Content.Shared.Chat;
using Robust.Shared.Console;
using Robust.Shared.Enums;
using Robust.Shared.Maths;
using Robust.Shared.Network;

namespace Content.Server._Inferus.Mothroach;

[AnyCommand]
public sealed partial class MothroachCommand : IConsoleCommand
{
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private IServerNetManager _net = default!;

    public string Command => "mothroach";
    public string Description => Loc.GetString("mothroach-command-desc");
    public string Help => Loc.GetString("mothroach-command-help", ("command", Command));

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (shell.Player is not { } player)
        {
            shell.WriteError(Loc.GetString("shell-cannot-run-command-from-server"));
            return;
        }

        if (player.Status != SessionStatus.InGame)
            return;

        // Warn first: the runner should know exactly what's about to happen to their station.
        var warning = Loc.GetString("mothroach-warning");
        _chat.ChatMessageToOne(ChatChannel.Notifications, warning, warning, default, false,
            player.Channel, Color.FromHex("#FFD24A"));

        _net.ServerSendMessage(new MsgMothroachify(), player.Channel);
    }
}
