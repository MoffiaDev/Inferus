using Content.Shared._Inferus.Mothroach;
using Robust.Shared.Network;

namespace Content.Server._Inferus.Mothroach;

/// <summary>
/// Registers <see cref="MsgMothroachify"/> so <see cref="MothroachCommand"/> can send it.
/// </summary>
public sealed partial class MothroachSystem : EntitySystem
{
    [Dependency] private IServerNetManager _net = default!;

    public override void Initialize()
    {
        base.Initialize();
        _net.RegisterNetMessage<MsgMothroachify>();
    }
}