using Lidgren.Network;
using Robust.Shared.Network;
using Robust.Shared.Serialization;

namespace Content.Shared._Inferus.Mothroach;

/// <summary>
/// Server to client: turn the recipient's world sprites into random mothroach icons, one at
/// a time. Purely cosmetic and client-side; nothing is saved, so reconnecting puts the
/// station back to normal.
/// </summary>
public sealed class MsgMothroachify : NetMessage
{
    public override MsgGroups MsgGroup => MsgGroups.Command;

    public override void ReadFromBuffer(NetIncomingMessage buffer, IRobustSerializer serializer)
    {
    }

    public override void WriteToBuffer(NetOutgoingMessage buffer, IRobustSerializer serializer)
    {
    }
}