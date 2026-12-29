using Content.Shared._Funkystation.CCVar;
using Content.Shared._Funkystation.DeathBlackout;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Shared.Configuration;
using Robust.Shared.Timing;

namespace Content.Client._Funkystation.DeathBlackout;

// Inferus - rewrote
public sealed partial class DeathBlackoutSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IUserInterfaceManager _ui = default!;

    [Dependency] private EntityQuery<DeathBlackoutComponent> _blackoutQuery;

    public override void Shutdown()
    {
        base.Shutdown();

        StopMemorial();
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        UpdateMemorial(IsBlackout(), frameTime);
    }

    // true while the player is inside the post death window
    private bool IsBlackout()
    {
        if (!_cfg.GetCVar(DeathBlackoutCVars.Enabled))
            return false;

        if (_player.LocalEntity is not { } player)
            return false;

        return _blackoutQuery.TryComp(player, out var blackout) && _timing.CurTime < blackout.EndTime;
    }
}
