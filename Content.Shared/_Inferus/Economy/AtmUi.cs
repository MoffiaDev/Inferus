using Robust.Shared.Serialization;

namespace Content.Shared._Inferus.Economy;

/// <summary>
/// UI key for the Inferus ATM
/// </summary>
[Serializable, NetSerializable]
public enum AtmUiKey : byte
{
    Key
}

/// <summary>
/// Current state pushed to the ATM window: the acting character's balance plus an optional transient message.
/// </summary>
[Serializable, NetSerializable]
public sealed class AtmUiState : BoundUserInterfaceState
{
    public readonly int Balance;
    public readonly string? Message;
    public readonly bool IsError;

    public AtmUiState(int balance, string? message = null, bool isError = false)
    {
        Balance = balance;
        Message = message;
        IsError = isError;
    }
}

/// <summary>
/// Withdraw <see cref="Amount"/> credits from the character's balance as physical cash.
/// </summary>
[Serializable, NetSerializable]
public sealed class AtmWithdrawMessage : BoundUserInterfaceMessage
{
    public readonly int Amount;

    public AtmWithdrawMessage(int amount)
    {
        Amount = amount;
    }
}

/// <summary>
/// Transfer <see cref="Amount"/> credits to the character named <see cref="RecipientName"/>.
/// </summary>
[Serializable, NetSerializable]
public sealed class AtmTransferMessage : BoundUserInterfaceMessage
{
    public readonly string RecipientName;
    public readonly int Amount;

    public AtmTransferMessage(string recipientName, int amount)
    {
        RecipientName = recipientName;
        Amount = amount;
    }
}
