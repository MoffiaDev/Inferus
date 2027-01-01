using Content.Shared._Impstation.PersonalEconomy.Components;
using Content.Shared.PDA; // Inferus
using Robust.Shared.Network; // NetUserId for the own-card ownership stamp

namespace Content.Server._Impstation.PersonalEconomy;

/// <summary>
/// partial bridge onto the Impstation PersonalEconomy banking system. The character
/// balance system (DB-persisted per-character money) rides on top of the scrip bank accounts,
/// so it needs the owned-account lookup, which is private in the ported banking code.
/// </summary>
public sealed partial class ServerBankingSystem
{
    /// <summary>
    /// public wrapper around the private owned-account lookup (id bank card -> account),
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

    /// <summary>
    /// makes sure the blank bank card that spawns in the player's PDA gets linked to a
    /// scrip account. PDAs start with a blank card (Funky partial pda.yml); an unlinked card has
    /// no account to hold the character's persisted balance, so this creates (or reuses) the
    /// account and writes it to the card. Called from CharacterBalanceSystem on spawn.
    /// </summary>
    public bool EnsureBankCardAccount(EntityUid player, NetUserId userId, string accountName)
    {
        if (!_inventory.TryGetSlotEntity(player, "idcard", out var pdaUid))
            return false;
        if (!TryComp<PdaComponent>(pdaUid, out var pda) || pda.BankCardSlot?.ContainerSlot is not { } slotContainer)
            return false;
        if (slotContainer.ContainedEntity is not { } cardUid || !TryComp<BankCardComponent>(cardUid, out var cardComp))
            return false;

        if (cardComp.AccountNumber.Number != 0 && TryGetAccount(cardComp.AccountNumber, out var existing))
        {
            // already this character's own account: leave it alone
            if (existing.Value.Comp.OwnerUserId == userId)
                return true;

            // somebody else's card ended up in this character's PDA: unlink it so it can't
            // smuggle their account onto this character, then mint a fresh account below.
            WriteAccountToCard((cardUid, cardComp), default);
        }

        var account = CreateNewAccount(accountName, ResolveAccountParent(player));
        // the banking system's spawn hook runs before this link exists, so stamp
        // ownership here; it gates the PIN reply and the round-end fund save.
        account.Comp.OwnerUserId = userId;
        WriteAccountToCard((cardUid, cardComp), account.Comp.AccountNumber);
        return true;
    }
}
