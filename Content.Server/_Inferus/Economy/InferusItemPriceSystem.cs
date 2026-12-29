using Content.Shared._Inferus.Economy;
using Content.Shared.Clothing.Components;
using Content.Shared.GameTicking;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Inferus.Economy;

/// <summary>
/// Vending machine price randomization: each round, every item drawn from a price category gets
/// one price rolled from the category's range and keeps it for the whole round, so prices differ
/// between rounds but never change under a customer's feet.
/// Loosely based on the Starlight fork's ItemPriceManager
/// (https://github.com/ss14Starlight/space-station-14), without its per-item prototype components:
/// categories are guessed from prototype IDs instead.
/// </summary>
public sealed partial class InferusItemPriceSystem : EntitySystem
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;

    private readonly Dictionary<string, int> _prices = [];
    private Dictionary<string, (int Min, int Max)>? _categories;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ => Reset());
    }

    /// <summary>
    /// Clears all rolled prices so the next round starts fresh.
    /// </summary>
    public void Reset()
    {
        _prices.Clear();
    }

    /// <summary>
    /// Gets (rolling once if needed) the stable per-round price for a prototype within a category.
    /// Returns null when the category does not exist.
    /// </summary>
    public int? GetPriceForPrototype(string prototypeId, string category)
    {
        if (_prices.TryGetValue(prototypeId, out var price))
            return price;

        var categories = GetCategories();
        if (!categories.TryGetValue(category, out var range))
            return null;

        var rolled = _random.Next(Math.Min(range.Min, range.Max), Math.Max(range.Min, range.Max) + 1);
        _prices[prototypeId] = rolled;
        return rolled;
    }

    private Dictionary<string, (int Min, int Max)> GetCategories()
    {
        if (_categories != null)
            return _categories;

        var dict = new Dictionary<string, (int Min, int Max)>();
        foreach (var proto in _prototypes.EnumeratePrototypes<InferusPriceCategoryPrototype>())
        {
            // Guard against bad data (min > max etc.)
            var min = proto.Min;
            var max = proto.Max;
            if (min <= 0 && max <= 0)
                continue;
            if (min > max)
                (min, max) = (max, min);
            dict[proto.ID] = (min, max);
        }

        _categories = dict;
        return _categories;
    }

    /// <summary>
    /// Guesses the price category of a vending-machine item from its prototype.
    /// Returns null when nothing fits; the caller then falls back to the item's estimated value.
    /// </summary>
    public string? GuessCategory(EntityPrototype proto)
    {
        var id = proto.ID.ToLowerInvariant();

        if (id.Contains("cig"))
            return "Cigarettes";
        if (id.Contains("cola") || id.Contains("drink") || id.Contains("soda") || id.Contains("beer")
            || id.Contains("juice") || id.Contains("wine") || id.Contains("coffee") || id.Contains("tea"))
            return "Drinks";
        if (id.Contains("snack") || id.Contains("chips") || id.Contains("donk") || id.Contains("candy")
            || id.Contains("choco") || id.Contains("cookie") || id.Contains("nutribrick") || id.Contains("ramen")
            || id.Contains("noodle") || id.Contains("meat") || id.Contains("bread") || id.Contains("burger"))
            return "Food";
        if (id.Contains("pill") || id.Contains("medic") || id.Contains("bandage") || id.Contains("ointment")
            || id.Contains("bottle") && id.Contains("med"))
            return "Medical";
        if (proto.TryGetComponent<ClothingComponent>(out _)
            || id.Contains("uniform") || id.Contains("shoes") || id.Contains("gloves") || id.Contains("belt")
            || id.Contains("backpack") || id.Contains("hat") || id.Contains("mask") || id.Contains("coat")
            || id.Contains("jacket") || id.Contains("jumpsuit") || id.Contains("glasses"))
            return "Clothing";

        return null;
    }
}