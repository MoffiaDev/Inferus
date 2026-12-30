// Inferus - crew record editing: remembers which character profile slot a mob spawned from,
// so console record edits can be persisted back to the player's profile (ConsentSystem pattern).
using Robust.Shared.Network;

namespace Content.Server._Inferus.Records;

[RegisterComponent]
public sealed partial class CharacterRecordProfileSlotComponent : Component
{
    [ViewVariables]
    public NetUserId User;

    [ViewVariables]
    public int Slot;
}