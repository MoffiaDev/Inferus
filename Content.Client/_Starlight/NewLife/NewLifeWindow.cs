// Ported from Starlight (https://github.com/ss14Starlight/space-station-14) and adapted to
// Inferus. Starlight License (MIT-based, see LICENSE-Starlight.txt in the source repo and
// README.md attribution in Inferus).
using System.Numerics;
using Content.Client._ES.Spawning.Ui;
using Content.Client.Lobby;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Timing;

namespace Content.Client._Starlight.NewLife;

/// <summary>
/// Starlight port: the new-life window. It frames the ES late-join spawn menu
/// (Content.Client._ES.Spawning.Ui.ESSpawningWindow - Inferus's replacement for the stock
/// LateJoinGui) and shows the player's remaining lives / cooldown in its title. Character slots
/// used this round, running out of lives, and the post-ghost cooldown disable the menu's picker
/// via the _Starlight ESSpawningWindow partial; picking a job submits the spawn request and
/// closes this window.
/// </summary>
/// <remarks>
/// Inferus adaptation: Starlight's version embedded its own lobby LateJoinGui. Inferus late-joins
/// through the ES spawn menu instead, so this window embeds that menu's contents.
/// </remarks>
public sealed partial class NewLifeWindow : DefaultWindow
{
    private readonly IClientPreferencesManager _preferencesManager = default!;
    [Dependency] private IGameTiming _gameTiming = default!;

    private int _remainingLives = 5;
    private int _maxLives = 5;
    private TimeSpan _lastGhostTime = TimeSpan.Zero;
    private TimeSpan _cooldown = TimeSpan.Zero;

    private readonly ESSpawningWindow _esSpawnWindow;

    public NewLifeWindow(IClientPreferencesManager preferencesManager)
    {
        _preferencesManager = preferencesManager;

        // Room for the ES menu (950x635) plus this window's title bar.
        SetSize = new Vector2(960, 675);
        MinSize = new Vector2(960, 675);
        _esSpawnWindow = new ESSpawningWindow();
        IoCManager.InjectDependencies(this);
        UpdateTitle();

        // Starlight port: embed the ES spawn menu's contents into this window instead of opening
        // a second window; the menu's job buttons submit the join and close us via the hook below.
        _esSpawnWindow.ContentsContainer.Orphan();
        _esSpawnWindow.ContentsContainer.Margin = new Thickness(0, 25, 0, 0);
        AddChild(_esSpawnWindow.ContentsContainer);
        _esSpawnWindow.NewLifeJobPressed += Close;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            // The ES window unsubscribes from the singleton managers in its Close() override;
            // calling it here keeps those subscriptions from leaking when this window goes away.
            _esSpawnWindow.Close();
        }
    }

    //force update the title text
    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        UpdateTitle();
        // re-applies the used-slot / lives / cooldown disables, including when the cooldown ticks over
        _esSpawnWindow.NewLifeApplyConstraints();
    }

    private void UpdateTitle()
    {
        //decide between normal title and cooldown title
        if (_lastGhostTime + _cooldown > _gameTiming.CurTime)
        {
            var timeLeft = _lastGhostTime + _cooldown - _gameTiming.CurTime;
            Title = Loc.GetString("ghost-new-life-window-title-cooldown", ("time", timeLeft.ToString(@"hh\:mm\:ss")));
        }
        else
        {
            Title = Loc.GetString("ghost-new-life-window-title", ("remainingLives", _remainingLives), ("maxLives", _maxLives));
        }
    }

    /// <summary>
    /// Applies a fresh server state push (used slots, remaining lives, cooldown) to the window
    /// and the embedded ES spawn menu.
    /// </summary>
    public void ReloadUI(HashSet<int> usedSlots, int remainingLives, int maxLives, TimeSpan lastGhostTime, TimeSpan cooldown)
    {
        _remainingLives = remainingLives;
        _maxLives = maxLives;
        _lastGhostTime = lastGhostTime;
        _cooldown = cooldown;
        _esSpawnWindow.SetNewLifeState(usedSlots, remainingLives, lastGhostTime, cooldown);
        UpdateTitle();
    }
}
