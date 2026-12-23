using System.Linq;
using Content.Shared._Inferus.Mobs.Components;
using Content.Shared.Humanoid;
using Robust.Client.GameObjects;
using Robust.Shared.GameObjects;

namespace Content.Client._Inferus.Mobs;

/// <summary>
/// Renders the eyes of mobs marked with <see cref="AnomalyGlowEyesComponent"/> without shading, so they stay visible and appear to glow in the darkness.
/// </summary>
public sealed partial class AnomalyGlowEyesVisualSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;

    private const float RetryTimeout = 10f;

    /// <summary>Mobs awaiting their eyes layer, mapped to the time left to keep retrying.</summary>
    private readonly Dictionary<EntityUid, float> _pending = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AnomalyGlowEyesComponent, MapInitEvent>(OnMarkerMapInit);
    }

    private void OnMarkerMapInit(Entity<AnomalyGlowEyesComponent> ent, ref MapInitEvent args)
    {
        if (!TryGlow(ent.Owner))
            _pending[ent.Owner] = RetryTimeout;
    }

    public override void Update(float frameTime)
    {
        if (_pending.Count == 0)
            return;

        foreach (var mob in _pending.Keys.ToArray())
        {
            if (TryGlow(mob))
            {
                _pending.Remove(mob);
                continue;
            }

            var remaining = _pending[mob] - frameTime;
            if (Deleted(mob) || remaining <= 0f)
                _pending.Remove(mob);
            else
                _pending[mob] = remaining;
        }
    }

    /// <summary>
    /// Marks the mob's eyes layer unshaded. Returns false when the eyes layer does not exist yet
    /// (or the mob has no eyes at all), so the caller can retry.
    /// </summary>
    private bool TryGlow(EntityUid mob)
    {
        if (Deleted(mob) || !_sprite.LayerMapTryGet(mob, HumanoidVisualLayers.Eyes, out var index, false))
            return false;

        if (!TryComp<SpriteComponent>(mob, out var sprite))
            return false;

        sprite.LayerSetShader(index, "unshaded");
        return true;
    }
}
