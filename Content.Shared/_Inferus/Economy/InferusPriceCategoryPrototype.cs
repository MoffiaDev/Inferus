using Robust.Shared.Prototypes;

namespace Content.Shared._Inferus.Economy;

/// <summary>
/// A random price range for vending machine stock. Each round, every item in a category
/// gets one price drawn from [Min, Max] and keeps it for the whole round.
/// </summary>
[Prototype]
public sealed partial class InferusPriceCategoryPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField]
    public int Min;

    [DataField]
    public int Max;
}