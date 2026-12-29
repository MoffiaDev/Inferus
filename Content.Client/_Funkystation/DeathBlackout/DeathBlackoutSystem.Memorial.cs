using Content.Client.Audio;
using Content.Client._Starlight.Audio;
using Robust.Client.Audio;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Components;
using Robust.Shared.Player;

namespace Content.Client._Funkystation.DeathBlackout;

// the same thing but funny
public sealed partial class DeathBlackoutSystem
{
    [Dependency] private AudioSystem _audioSystem = null!;
    [Dependency] private ContentAudioSystem _contentAudio = null!;
    [Dependency] private VacuumHearingSystem _vacuumHearing = null!;

    private static readonly SoundSpecifier MemorialMusic = new SoundCollectionSpecifier("FunkyMemorial");

    // seconds
    private const float MusicFadeOut = 3f;

    private MemorialControl? _memorial;
    private EntityUid? _memorialMusic;

    // Inferus: pop-up delay
    private const float PopDelay = 0.2f;
    private float _popDelay;

    private void UpdateMemorial(bool blackout, float frameTime)
    {
        if (!blackout || _player.LocalEntity is not { } player || !_blackoutQuery.TryComp(player, out var comp) || !comp.Memorial)
        {
            StopMemorial();
            _popDelay = 0f;
            return;
        }

        if (_memorial != null)
            return;

        _popDelay += frameTime;
        if (_popDelay < PopDelay)
            return;

        // Inferus: the memorial replaces the removed blackout overlay. It parents into the game
        // screen's ViewportContainer so it only covers the viewport and leaves the UI visible.
        var container = _ui.ActiveScreen?.FindControl<LayoutContainer>("ViewportContainer");
        if (container == null)
            return; // screen transition; retry next frame

        _memorial = new MemorialControl(player);
        LayoutContainer.SetAnchorAndMarginPreset(_memorial, LayoutContainer.LayoutPreset.Wide);
        // Inferus
        _memorial.Margin = new Thickness(0, 0, 0, -64);
        container.AddChild(_memorial);
        _memorial.SetPositionInParent(container.ChildCount - 1);

        // Inferus - world goes silent for the piano via VacuumHearingSystem (the single-target
        // GetOcclusionOverride belongs to it); the piano itself plays with NoOcclusion.
        _contentAudio.DisableAmbientMusic();
        var piano = _audioSystem.PlayGlobal(MemorialMusic, Filter.Local(), false, AudioParams.Default);
        _memorialMusic = piano?.Entity;
        if (piano is { } played)
            played.Component.Flags |= AudioFlags.NoOcclusion;
        _vacuumHearing.ExternalSilence = true;
    }

    private void StopMemorial()
    {
        if (_memorial == null)
            return;

        _memorial.Orphan();
        _memorial = null;

        // piano follows you out, world speaks again
        _vacuumHearing.ExternalSilence = false;
        _contentAudio.FadeOut(_memorialMusic, duration: MusicFadeOut);
        _memorialMusic = null;
    }
}
