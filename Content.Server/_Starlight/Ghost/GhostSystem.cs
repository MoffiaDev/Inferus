using Content.Server._Starlight.NewLife;
using Content.Shared.Mind;

namespace Content.Server.Ghost;

public sealed partial class GhostSystem
{
    [Dependency] private NewLifeSystem _newLifeSystem = default!;

    /// <summary>
    /// tells the new-life system when this character ghosted, so the
    /// new-life cooldown (newlife.ghost_cooldown) starts from this moment.
    /// </summary>
    private void StarlightSaveGhostTime(MindComponent mind)
        => _newLifeSystem.SaveGhostTime(mind.UserId!.Value, GameTiming.CurTime);
}
