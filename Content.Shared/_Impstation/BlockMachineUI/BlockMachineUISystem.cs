using Content.Shared.Popups;
using Content.Shared.UserInterface;
using Content.Shared.Whitelist;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared._Impstation.BlockMachineUI;

public sealed partial class SharedBlockMachineUISystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BlockMachineUIComponent, UserOpenActivatableUIAttemptEvent>(OnUIOpenAttempt);
    }

    public void OnUIOpenAttempt(Entity<BlockMachineUIComponent> ent, ref UserOpenActivatableUIAttemptEvent args)
    {
        if (ent.Comp.Whitelist == null && ent.Comp.Blacklist == null)
            args.Cancel();

        if (_whitelist.IsWhitelistPassOrNull(ent.Comp.Whitelist, args.Target) && _whitelist.IsWhitelistFailOrNull(ent.Comp.Blacklist, args.Target))
            return;

        args.Cancel();

        if (_net.IsClient && _timing.IsFirstTimePredicted && ent.Comp.PopupText != null)
            _popup.PopupEntity(Loc.GetString(ent.Comp.PopupText), ent, ent);
    }
}
