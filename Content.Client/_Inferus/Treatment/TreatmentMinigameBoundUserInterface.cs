using Content.Shared._Inferus.Treatment;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._Inferus.Treatment;

[UsedImplicitly]
public sealed class TreatmentMinigameBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private GauzeMinigameControl? _control;

    protected override void Open()
    {
        base.Open();

        // The control puts itself over the game viewport
        var uiManager = IoCManager.Resolve<IUserInterfaceManager>();
        _control = new GauzeMinigameControl();
        uiManager.WindowRoot.AddChild(_control);

        _control.Lap += () => SendMessage(new TreatmentLapMessage());
        _control.CloseRequested += Close;
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is TreatmentMinigameState minigame)
        {
            _control?.SetShake(minigame.Shake);
            _control?.SetPain(minigame.Pain);
            _control?.SetAlertness(minigame.Alertness);
            _control?.SetLimbScale(minigame.LimbScale);
            _control?.SetStack(minigame.StackCount);
        }
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (!disposing)
            return;

        _control?.FadeOut();
        _control = null;
    }
}
