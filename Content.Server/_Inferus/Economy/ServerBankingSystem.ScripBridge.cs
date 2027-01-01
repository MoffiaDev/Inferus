using Content.Shared._Impstation.PersonalEconomy.Components;

namespace Content.Server._Impstation.PersonalEconomy;

/// <summary>
/// Inferus: partial bridge onto the Impstation PersonalEconomy banking system. The character
/// balance system (DB-persisted per-character money) rides on top of the scrip bank accounts,
/// so it needs the owned-account lookup, which is private in the ported banking code.
/// </summary>
public sealed partial class ServerBankingSystem
{
    /// <summary>
    /// Inferus: public wrapper around the private owned-account lookup (id bank card -> account),
    /// used by <see cref="_Inferus.Economy.CharacterBalanceSystem"/> to bind a player's in-round
    /// scrip account to their persisted character balance.
    /// </summary>
    public bool TryGetPlayerScripAccount(EntityUid player, out Entity<BankAccountComponent> account)
    {
        if (TryGetOwnedAccount(player, out var owned))
        {
            account = owned.Value;
            return true;
        }

        account = default;
        return false;
    }
}