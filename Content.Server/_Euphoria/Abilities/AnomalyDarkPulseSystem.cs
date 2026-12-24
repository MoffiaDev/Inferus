using Content.Server.Ghost;
using Content.Shared._Euphoria.Abilities;
using Content.Shared.Ghost.Components;
using Content.Shared.Light.Components;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.GameObjects;

namespace Content.Server._Euphoria.Abilities;

/// <summary>
/// boo! if it was jank
/// </summary>
public sealed partial class AnomalyDarkPulseSystem : EntitySystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private GhostSystem _ghost = default!;
    [Dependency] private SharedAudioSystem _audio = default!;

    private const float PulseRadius = 7f;
    private const string PulseSound = "/Audio/Effects/sparks1.ogg";

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<AnomalyDarkPulseEvent>(OnPulse);
    }

    private void OnPulse(AnomalyDarkPulseEvent args)
    {
        var uid = args.Performer;

        foreach (var light in _lookup.GetEntitiesInRange(uid, PulseRadius, flags: LookupFlags.StaticSundries))
            if (HasComp<PoweredLightComponent>(light))
                _ghost.DoGhostBooEvent(light, GhostBooIntensity.Normal);

        _audio.PlayPvs(new SoundPathSpecifier(PulseSound), uid);
        args.Handled = true;
    }
}
