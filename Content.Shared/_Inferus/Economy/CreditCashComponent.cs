namespace Content.Shared._Inferus.Economy;

/// <summary>
/// Marks physical credit cash. Only credit cash is accepted by ATMs and the credit economy;
/// plain spesos (SpaceCash) cannot be used in its place.
/// </summary>
[RegisterComponent]
public sealed partial class CreditCashComponent : Component
{
}