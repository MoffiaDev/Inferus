using Robust.Shared.GameObjects;
using Robust.Shared.Serialization;

namespace Content.Shared._Inferus.Medals;

/// <summary>
/// BUI key for the medal award window (awarder reason prompt and recipient consent prompt).
/// </summary>
public enum MedalAwardKey : byte
{
    Key
}

/// <summary>
/// state for the medal award window. The awarder sees a reason text box; the recipient
/// sees the medal and the awarder's reason (if any) and only gets a text box when the awarder
/// gave no reason.
/// </summary>
[Serializable, NetSerializable]
public sealed class MedalAwardState : BoundUserInterfaceState
{
    public bool IsAwarder { get; set; }
    public string MedalName { get; set; } = string.Empty;
    /// <summary>The name of the other party: the recipient (awarder view) or the awarder (recipient view).</summary>
    public string? OtherPartyName { get; set; }
    public string? GivenReason { get; set; }
}

/// <summary>
/// the awarder submits (or skips) their reason; the flow then moves to the recipient.
/// </summary>
[Serializable, NetSerializable]
public sealed class MedalAwardGiveReasonMsg : BoundUserInterfaceMessage
{
    public readonly string Reason;

    public MedalAwardGiveReasonMsg(string reason)
    {
        Reason = reason;
    }
}

/// <summary>
/// the awarder backs out; the offer disappears.
/// </summary>
[Serializable, NetSerializable]
public sealed class MedalAwardCancelMsg : BoundUserInterfaceMessage
{
}

/// <summary>
/// the recipient accepts; the medal transfers and an employment record entry is written.
/// An optional reason is only honored when the awarder gave none.
/// </summary>
[Serializable, NetSerializable]
public sealed class MedalAwardAcceptMsg : BoundUserInterfaceMessage
{
    public readonly string? Reason;

    public MedalAwardAcceptMsg(string? reason)
    {
        Reason = reason;
    }
}

/// <summary>
/// the recipient declines (or dismisses the prompt); the offer disappears.
/// </summary>
[Serializable, NetSerializable]
public sealed class MedalAwardDeclineMsg : BoundUserInterfaceMessage
{
}
