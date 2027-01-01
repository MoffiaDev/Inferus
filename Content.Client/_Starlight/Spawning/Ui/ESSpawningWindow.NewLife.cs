// Starlight port (Inferus): new-life state for the ES spawn menu (ESSpawningWindow). The
// new-life window (Content.Client._Starlight.NewLife.NewLifeWindow) embeds this window's
// contents and pushes the server's new-life state into it; the constraints are re-applied every
// frame from the new-life window's FrameUpdate.
using System.Linq;
using Content.Client.Lobby.UI;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Timing;

namespace Content.Client._ES.Spawning.Ui;

public sealed partial class ESSpawningWindow
{
    [Dependency] private IGameTiming _newLifeTiming = default!;

    private bool _newLifeActive;
    private HashSet<int> _newLifeUsedSlots = [];
    private int _newLifeRemainingLives;
    private TimeSpan _newLifeLastGhostTime;
    private TimeSpan _newLifeCooldown;

    /// <summary>
    /// Starlight port: invoked after a job button submits a spawn request, so the embedding
    /// new-life window can close itself. Invoked from the marked edit in the ES window's job
    /// button handler.
    /// </summary>
    public event Action? NewLifeJobPressed;

    /// <summary>
    /// Starlight port: activates the new-life constraints and pushes them into the character
    /// picker. Called by the new-life window when server state arrives.
    /// </summary>
    public void SetNewLifeState(HashSet<int> usedSlots, int remainingLives, TimeSpan lastGhostTime, TimeSpan cooldown)
    {
        _newLifeActive = true;
        _newLifeUsedSlots = usedSlots;
        _newLifeRemainingLives = remainingLives;
        _newLifeLastGhostTime = lastGhostTime;
        _newLifeCooldown = cooldown;

        RebuildCharacterPicker();
    }

    /// <summary>
    /// Starlight port: disables the picker buttons whose character slot was used this round,
    /// plus every button when no lives remain or the ghost cooldown is still running. A disabled
    /// button that is still pressed would submit its slot, so it gets unpressed. No-op unless
    /// new-life constraints are active (the regular lobby late-join flow never activates them).
    /// </summary>
    public void NewLifeApplyConstraints()
    {
        if (!_newLifeActive || _preferencesManager.Preferences is not { } preferences)
            return;

        // The picker builds one button per character in Preferences.Characters order, so zip the
        // buttons with the slot keys to recover each button's slot (CharacterPickerButton does
        // not expose its profile).
        var slots = preferences.Characters.Select(pair => pair.Key).ToList();
        var onCooldown = _newLifeLastGhostTime + _newLifeCooldown > _newLifeTiming.CurTime;

        foreach (var (control, slot) in CharacterList.Children.Zip(slots))
        {
            if (control is not CharacterPickerButton pickerButton)
                continue;

            pickerButton.Disabled = _newLifeUsedSlots.Contains(slot)
                || _newLifeRemainingLives <= 0
                || onCooldown;

            if (pickerButton is { Disabled: true, Pressed: true })
                pickerButton.Pressed = false;
        }
    }
}
