using Robust.Shared.Serialization;

namespace Content.Shared.VendingMachines;

[Serializable, NetSerializable]
public sealed class VendingMachineEjectMessage(InventoryType type, string id) : BoundUserInterfaceMessage
{
    public readonly InventoryType Type = type;
    public readonly string ID = id;
}

[Serializable, NetSerializable]
public enum VendingMachineUiKey
{
    Key
}

// Start Inferus - economy: balance queries for paid vending machines
[Serializable, NetSerializable]
public sealed class VendingMachineRequestBalanceMessage : BoundUserInterfaceMessage
{
}

[Serializable, NetSerializable]
public sealed class VendingMachineBalanceUpdateMessage : BoundUserInterfaceMessage
{
    public readonly int Balance;

    public VendingMachineBalanceUpdateMessage(int balance)
    {
        Balance = balance;
    }
}
// End Inferus
