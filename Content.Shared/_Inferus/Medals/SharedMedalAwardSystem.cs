using Content.Shared._Floof.OfferItem;
using Content.Shared.Tag;
using Robust.Shared.Prototypes;

namespace Content.Shared._Inferus.Medals;

/// <summary>
/// raised on the awarder when an offered item turns out to be a medal; the server-side
/// medal award system takes over the offer from there.
/// </summary>
public sealed class MedalOfferInterceptedEvent : EntityEventArgs
{
    public EntityUid Awarder;
    public EntityUid Recipient;
    /// <summary>The offered item as stored in the offer component (possibly a virtual item).</summary>
    public EntityUid Item;
    /// <summary>The real item being offered.</summary>
    public EntityUid RealItem;
}

/// <summary>
/// shared medal award helpers. Holds component access to the offer-item component so
/// the server flow can reset offer state without touching _Floof internals.
/// </summary>
public abstract partial class SharedMedalAwardSystem : EntitySystem
{
    [Dependency] private TagSystem _tags = default!;

    private static readonly ProtoId<TagPrototype> MedalTag = "Medal";

    /// <summary>
    /// Whether the given entity is an actual medal (Tag "Medal"). Pins and other trinkets lack the
    /// tag and are excluded by design.
    /// </summary>
    public bool IsMedal(EntityUid item) => _tags.HasTag(item, MedalTag);

    /// <summary>
    /// Resets the awarder's offer state; they are no longer offering anything.
    /// </summary>
    public void ClearOfferState(EntityUid awarder)
    {
        if (!TryComp<OfferItemComponent>(awarder, out var offerItem))
            return;

        offerItem.IsInOfferMode = false;
        offerItem.IsInReceiveMode = false;
        offerItem.Hand = null;
        offerItem.ReceivingFrom = null;
        offerItem.Item = null;

        Dirty(awarder, offerItem);
    }
}
