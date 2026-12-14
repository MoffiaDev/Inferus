using Content.Client.Gameplay;
using Content.Client.UserInterface.Controls;
using Content.Client.UserInterface.Systems.MenuBar.Widgets;
using Content.Shared.Input;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controllers;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Input.Binding;
using static Robust.Client.UserInterface.Controls.BaseButton;

namespace Content.Client._Starlight.Language;

public sealed class LanguageUIController : UIController, IOnStateEntered<GameplayState>, IOnStateExited<GameplayState>
{
    private LanguageMenuWindow? _window;
    private MenuButton? LanguageButton => UIManager.GetActiveUIWidgetOrNull<GameTopMenuBar>()?.LanguageButton;

    public void OnStateEntered(GameplayState state)
    {
        _window = UIManager.CreateWindow<LanguageMenuWindow>();
        _window.OnOpen += OnWindowOpen;
        _window.OnClose += OnWindowClosed;

        if (LanguageButton != null)
            LanguageButton.OnPressed += LanguageButtonPressed;

        CommandBinds.Builder
            .Bind(ContentKeyFunctions.OpenLanguageMenu,
                InputCmdHandler.FromDelegate(_ => ToggleLanguageMenu()))
            .Register<LanguageUIController>();
    }

    public void OnStateExited(GameplayState state)
    {
        if (_window == null)
            return;

        if (LanguageButton != null)
            LanguageButton.OnPressed -= LanguageButtonPressed;

        _window.OnOpen -= OnWindowOpen;
        _window.OnClose -= OnWindowClosed;
        _window.Dispose();
        _window = null;
        CommandBinds.Unregister<LanguageUIController>();
    }

    private void LanguageButtonPressed(ButtonEventArgs args)
        => ToggleLanguageMenu();

    private void ToggleLanguageMenu()
    {
        if (_window == null)
            return;

        if (_window.IsOpen)
        {
            UIManager.ClickSound();
            _window.Close();
        }
        else
        {
            _window.OpenCentered();
        }
    }

    private void OnWindowOpen()
    {
        if (LanguageButton != null)
            LanguageButton.Pressed = true;
    }

    private void OnWindowClosed()
    {
        if (LanguageButton != null)
            LanguageButton.Pressed = false;
    }
}
