using Content.Shared._Impstation.PersonalEconomy.Components;
using Content.Shared._Impstation.PersonalEconomy.Events;
using Content.Shared.Mind.Components; // MindContainerComponent for the spawn job lookup
using Content.Shared.PDA; // Inferus
using Content.Shared.Roles; // DepartmentPrototype
using Content.Shared.Roles.Jobs; // SharedJobSystem for the job -> department lookup
using Robust.Shared.Network; // NetUserId for the own-card ownership stamp
using Robust.Shared.Player; // ICommonSession for the PIN push
using Robust.Shared.Prototypes; // ProtoId<JobPrototype>

namespace Content.Server._Impstation.PersonalEconomy;

/// <summary>
/// partial bridge onto the Impstation PersonalEconomy banking system. The character
/// balance system (DB-persisted per-character money) rides on top of the scrip bank accounts,
/// so it needs the owned-account lookup, which is private in the ported banking code.
/// </summary>
public sealed partial class ServerBankingSystem
{
    // job -> department lookup so the new account gets its job salary and the payroll
    // transaction can show the department's lore sender name.
    [Dependency] private SharedJobSystem _jobs = default!;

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
        if (!_inventory.TryGetSlotEntity(player, "id", out var pdaUid))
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

        // stamp the character's job salary and department onto the fresh account. The
        // ported CreateCardAccount path that did this is never called in Inferus, so without
        // this every spawned account has salary 0 and the payroll cycle (and economy_payday)
        // pays nobody. The department also drives the salary transaction's sender name
        // (inferus-economy-salary-sender-* strings in PayrollSystem).
        if (TryComp<MindContainerComponent>(player, out var mindContainer)
            && mindContainer.Mind is { } mind
            && _jobs.MindTryGetJobId(mind, out var jobId)
            && jobId is { })
        {
            var salary = GetSalaryForJob(jobId.Value.Id);
            if (salary > 0)
                SetAccountSalary(account.Comp.AccountNumber, salary);

            var department = ResolveDepartmentForJob(jobId.Value);
            if (department is { })
                SetAccountDepartment(account.Comp.AccountNumber, department, department == "Command");
        }

        return true;
    }

    /// <summary>
    /// finds the department prototype that lists the given job, so the account can
    /// carry a department string for pay withholding and the salary sender name.
    /// </summary>
    private string? ResolveDepartmentForJob(ProtoId<JobPrototype> job)
    {
        foreach (var dept in _proto.EnumeratePrototypes<DepartmentPrototype>())
        {
            if (dept.Roles.Contains(job))
                return dept.ID;
        }

        return null;
    }

    /// <summary>
    /// Sends the account's PIN to the owning player's client so the character info panel can
    /// show it. The banking system's own spawn-time push runs before this bridge creates the
    /// account (the card is still blank at that point), so the first-join PIN never reached the
    /// client and the panel could only show "----".
    /// </summary>
    public void SendPinToOwner(Entity<BankAccountComponent> account, ICommonSession session)
    {
        RaiseNetworkEvent(
            new BankPinResponseEvent(account.Comp.AccountNumber.Number, account.Comp.Pin.Number),
            session);
    }
}
