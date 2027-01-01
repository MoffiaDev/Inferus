// Ported from Funky Station (forky-station PR #136, port of RMC-14 PRs #2312/#2631, MIT).
// Inferus adaptation: Inferus already has its own ExplosionShockWaveOverlay (event-driven, used by
// the _Starlight nullspace effects) and its own ShockWave shader, so the original entity-query
// overlay was not ported. Instead, ExplosionShockWaveComponent entities are routed into the
// existing overlay's AddWave API from here.
using Content.Client._Funkystation.Explosion;
using Content.Shared._Funkystation.Explosion.Components;
using Content.Shared._Funkystation.Explosion.EntitySystems;
using Robust.Client.Graphics;

namespace Content.Client._Funkystation.Explosion.EntitySystem;

public sealed partial class ExplosionEffectSystem : SharedExplosionEffectSystem
{
    [Dependency] private IOverlayManager _overlayMan = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<ExplosionShockWaveComponent, ComponentInit>(OnShockWaveInit);
    }

    private void OnShockWaveInit(Entity<ExplosionShockWaveComponent> ent, ref ComponentInit args)
    {
        var mapPos = _transform.GetWorldPositionRotation(ent).WorldPosition;
        _overlayMan.GetOverlay<ExplosionShockWaveOverlay>().AddWave(mapPos, Transform(ent).MapID);
    }
}