using Content.Shared.Actions;
using Content.Shared.Overlays;

namespace Content.Server._Inferus.NightVision;

/// <summary>
/// Inferus - SharedNightVisionSystem only grants the nightvision toggle action on MapInit, and MapInit
/// never fires for a NightVisionComponent added to an entity that has already initialized. Runtime-granted
/// nightvision would therefore never get its toggle. This system
/// closes that gap, so any entity whose NightVisionComponent declares an Action but has not been granted it yet
/// gets the action on the next tick. Removal stays handled by SharedNightVisionSystem's ComponentShutdown
/// handler, so the toggle only ever exists while nightvision does.
/// </summary>
public sealed partial class NightVisionActionSystem : EntitySystem
{
    [Dependency] private SharedActionsSystem _actions = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<NightVisionComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.RelayOverlay || comp.Action is not {} action || comp.ActionEntity is not null)
                continue;

            // Same container semantics as the built-in grant: the action's container becomes the holder itself,
            // so SharedNightVisionSystem.OnToggleNightVisionEvent flips the holder's own nightvision.
            _actions.AddAction(uid, ref comp.ActionEntity, action);
        }
    }
}
