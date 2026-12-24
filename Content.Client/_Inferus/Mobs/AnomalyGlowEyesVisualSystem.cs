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

    private const float RetryTimeout = 15f;

    /// <summary>Mobs whose eyes layer has already been marked unshaded.</summary>
    private readonly HashSet<EntityUid> _glowed = new();

    /// <summary>Mobs still waiting for their eyes layer, mapped to the time left to keep retrying.</summary>
    private readonly Dictionary<EntityUid, float> _pending = new();

    public override void Initialize()
    {
        base.Initialize();

        // The component is usually added long after the mob itself initialised (Anomaly routing),
        // so MapInitEvent never fires for it; poll for un-glowed mobs instead and only use the
        // component event for cleanup.
        SubscribeLocalEvent<AnomalyGlowEyesComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnShutdown(Entity<AnomalyGlowEyesComponent> ent, ref ComponentShutdown args)
    {
        _glowed.Remove(ent.Owner);
        _pending.Remove(ent.Owner);
    }

    public override void Update(float frameTime)
    {
        var query = EntityQueryEnumerator<AnomalyGlowEyesComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            if (_glowed.Contains(uid))
                continue;

            if (TryGlow(uid))
                _glowed.Add(uid);
            else if (!_pending.ContainsKey(uid))
                _pending[uid] = RetryTimeout;
        }

        if (_pending.Count == 0)
            return;

        foreach (var mob in _pending.Keys.ToArray())
        {
            if (_glowed.Contains(mob))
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