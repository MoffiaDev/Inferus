namespace Content.Server._Inferus.Medals;

/// <summary>
/// n in-progress medal award, tracked on the awarder
/// </summary>
[RegisterComponent]
public sealed partial class MedalAwardComponent : Component
{
    public EntityUid Recipient;

    /// <summary>The offered item as stored in the offer component (possibly a virtual item).</summary>
    public EntityUid Item;

    /// <summary>The real medal being awarded.</summary>
    public EntityUid RealItem;

    /// <summary>The awarder's reason, if they entered one.</summary>
    public string? Reason;
}

/// <summary>
/// Inferus - marks the recipient of an in-progress medal award so their accept/decline messages
/// can be routed back to the awarder.
/// </summary>
[RegisterComponent]
public sealed partial class MedalAwardRecipientComponent : Component
{
    public EntityUid Awarder;
}
