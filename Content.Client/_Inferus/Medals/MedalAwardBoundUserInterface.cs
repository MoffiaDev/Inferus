using System;
using Content.Shared._Inferus.Medals;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._Inferus.Medals;

[UsedImplicitly]
public sealed partial class MedalAwardBoundUserInterface : BoundUserInterface
{
    private MedalAwardWindow? _window;
    private MedalAwardState? _state;

    public MedalAwardBoundUserInterface(EntityUid owner, Enum key) : base(owner, key)
    {
    }

    protected override void Open()
    {
        if (IsOpened)
            return;

        base.Open();

        _window = this.CreateWindow<MedalAwardWindow>();
        _window.OnGiveReason += reason => SendMessage(new MedalAwardGiveReasonMsg(reason));
        _window.OnCancel += () => SendMessage(new MedalAwardCancelMsg());
        _window.OnAccept += reason => SendMessage(new MedalAwardAcceptMsg(reason));
        _window.OnDecline += () => SendMessage(new MedalAwardDeclineMsg());
        _window.OnDismissed += () =>
        {
            // Dismissing the window counts as refusing the offer in any way.
            if (_state?.IsAwarder ?? false)
                SendMessage(new MedalAwardCancelMsg());
            else if (_state != null)
                SendMessage(new MedalAwardDeclineMsg());
        };
    }

    protected override void UpdateState(BoundUserInterfaceState baseState)
    {
        base.UpdateState(baseState);

        if (baseState is not MedalAwardState state)
            return;

        _state = state;
        _window?.SetContents(state);
    }
}
