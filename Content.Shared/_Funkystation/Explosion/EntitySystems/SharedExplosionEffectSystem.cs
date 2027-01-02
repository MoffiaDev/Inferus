using Content.Shared._Funkystation.Explosion.Components;
using Content.Shared.Throwing;
using Robust.Shared.Random;

namespace Content.Shared._Funkystation.Explosion.EntitySystems;

public abstract partial class SharedExplosionEffectSystem : EntitySystem
{
    [Dependency] private IRobustRandom _random = null!;
    [Dependency] private ThrowingSystem _throwing = null!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<ExplosionEffectComponent, ExplosiveTriggeredEvent>(OnExplosionEffectTriggered);
    }

    private void OnExplosionEffectTriggered(Entity<ExplosionEffectComponent> ent, ref ExplosiveTriggeredEvent args)
    {
        // The explosive entity is frequently terminated during triggering (or round cleanup),
        // so spawn effects at its position instead of attaching them to it. Attaching would
        // log "attempting to attach itself to a terminating entity" errors and fail integration tests.
        var coords = Transform(ent).Coordinates;

        foreach (var effect in ent.Comp.VisualEffects)
        {
            SpawnAtPosition(effect, coords);
        }

        if (ent.Comp.MaxShrapnel > 0)
        {
            foreach (var effect in ent.Comp.ShrapnelEffects)
            {
                var shrapnelCount = _random.Next(ent.Comp.MinShrapnel, ent.Comp.MaxShrapnel);
                for (var i = 0; i < shrapnelCount; i++)
                {
                    var angle = _random.NextAngle();
                    var direction = angle.ToVec().Normalized() * 10;
                    var shrapnel = SpawnAtPosition(effect, coords);
                    if (Exists(shrapnel))
                    {
                        _throwing.TryThrow(shrapnel, direction, ent.Comp.ShrapnelSpeed / 10);
                    }
                }
            }
        }
    }
}
