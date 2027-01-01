using Lidgren.Network;
using Robust.Shared.Network;
using Robust.Shared.Serialization;

namespace Content.Shared._Inferus.Economy;

/// <summary>
/// Server to client: the credit balance of each saved character slot, shown in the lobby
/// character list.
/// </summary>
public sealed class MsgCharacterBalances : NetMessage
{
    public override MsgGroups MsgGroup => MsgGroups.Command;

    /// <summary>Slot to balance.</summary>
    public Dictionary<int, int> Balances = new();

    public override void ReadFromBuffer(NetIncomingMessage buffer, IRobustSerializer serializer)
    {
        var count = buffer.ReadInt32();
        for (var i = 0; i < count; i++)
            Balances[buffer.ReadInt32()] = buffer.ReadInt32();
    }

    public override void WriteToBuffer(NetOutgoingMessage buffer, IRobustSerializer serializer)
    {
        buffer.Write(Balances.Count);
        foreach (var (slot, balance) in Balances)
        {
            buffer.Write(slot);
            buffer.Write(balance);
        }
    }
}