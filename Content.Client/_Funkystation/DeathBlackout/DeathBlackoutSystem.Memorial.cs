using System.Numerics;
using Content.Client.Audio;
using Robust.Client.Audio;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Audio;
using Robust.Shared.Map;
using Robust.Shared.Player;

namespace Content.Client._Funkystation.DeathBlackout;

// the same thing but funny
public sealed partial class DeathBlackoutSystem
{
    [Dependency] private AudioSystem _audioSystem = null!;
    [Dependency] private ContentAudioSystem _contentAudio = null!;

    private static readonly SoundSpecifier MemorialMusic = new SoundCollectionSpecifier("FunkyMemorial");

    // seconds
    private const float MusicFadeOut = 3f;

    // plenty
    private const float SilentOcclusion = 60f;

    private MemorialControl? _memorial;
    private EntityUid? _memorialMusic;

    private void UpdateMemorial(bool blackout)
    {
        if (!blackout || _player.LocalEntity is not { } player || !_blackoutQuery.TryComp(player, out var comp) || !comp.Memorial)
        {
            StopMemorial();
            return;
        }

        if (_memorial != null)
            return;

        // Inferus: the memorial replaces the removed blackout overlay. It parents into the game
        // screen's ViewportContainer so it only covers the viewport and leaves the rest of the UI alone.
        var container = _ui.ActiveScreen?.FindControl<LayoutContainer>("ViewportContainer");
        if (container == null)
            return; // screen transition; retry next frame

        _memorial = new MemorialControl(player);
        LayoutContainer.SetAnchorAndMarginPreset(_memorial, LayoutContainer.LayoutPreset.Wide);
        container.AddChild(_memorial);
        _memorial.SetPositionInParent(container.ChildCount - 1);

        // master volume has to stay up for the piano, so shut everyone else up one by one
        _contentAudio.DisableAmbientMusic();
        _audioSystem.GetOcclusionOverride += Silence;
        _memorialMusic = _audioSystem.PlayGlobal(MemorialMusic, Filter.Local(), false, AudioParams.Default)?.Entity;
    }

    private void StopMemorial()
    {
        if (_memorial == null)
            return;

        _memorial.Orphan();
        _memorial = null;

        // piano follows you out
        _audioSystem.GetOcclusionOverride -= Silence;
        _contentAudio.FadeOut(_memorialMusic, duration: MusicFadeOut);
        _memorialMusic = null;
    }

    private static float Silence(MapCoordinates listener, Vector2 delta, float distance, EntityUid? ignored)
    {
        return SilentOcclusion;
    }
}