using Content.Shared._Inferus.Economy;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client._Inferus.Economy;

/// <summary>
/// Bound user interface for the Inferus ATM. Loosely based on the Starlight fork's ATM BUI
/// (https://github.com/ss14Starlight/space-station-14).
/// </summary>
[UsedImplicitly]
public sealed class AtmBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [ViewVariables]
    private AtmWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindowCenteredLeft<AtmWindow>();
        _window.OnWithdraw += OnWithdraw;
        _window.OnTransfer += OnTransfer;
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is AtmUiState atmState)
            _window?.UpdateState(atmState);
    }

    private void OnWithdraw(int amount)
    {
        SendPredictedMessage(new AtmWithdrawMessage(amount));
    }

    private void OnTransfer(string recipient, int amount)
    {
        SendPredictedMessage(new AtmTransferMessage(recipient, amount));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing)
            return;

        if (_window is not { } window)
            return;

        window.OnWithdraw -= OnWithdraw;
        window.OnTransfer -= OnTransfer;
        window.OnClose -= Close;
        window.Dispose();
    }
}