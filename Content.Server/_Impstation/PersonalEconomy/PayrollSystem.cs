using Content.Shared._Impstation.PersonalEconomy.Components;
using Content.Shared.CriminalRecords;
using Content.Shared.Security;
using Content.Shared.StationRecords;
using Content.Shared.StationRecords.Systems;
using Robust.Shared.Timing;

namespace Content.Server._Impstation.PersonalEconomy;

/// <summary>
/// the payroll systemmmm
/// </summary>
public sealed partial class PayrollSystem : EntitySystem
{
    [Dependency] private ServerBankingSystem _banking = null!;
    [Dependency] private IGameTiming _timing = null!;
    [Dependency] private SharedTransformSystem _xform = null!;
    [Dependency] private StationRecordsSystem _records = null!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<StationPayrollComponent, MapInitEvent>(OnMapInit);
    }

    private void OnMapInit(Entity<StationPayrollComponent> ent, ref MapInitEvent args)
    {
        if (ent.Comp.AccountCreated)
            return;

        // the station gets its own account to pay salaries out of
        var account = _banking.CreateNewAccount(Loc.GetString("nanobank-station-bank"), ent.Owner);
        account.Comp.IsStationAccount = true;
        Dirty(account);
        ent.Comp.StationAccount = account.Comp.AccountNumber;
        ent.Comp.NextPayout = _timing.CurTime + ent.Comp.PayoutInterval;
        ent.Comp.InitialFundTime = _timing.CurTime + ent.Comp.InitialFundDelay;
        ent.Comp.AccountCreated = true;
        Dirty(ent);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<StationPayrollComponent>();
        while (query.MoveNext(out var uid, out var payroll))
        {
            if (LifeStage(uid) < EntityLifeStage.MapInitialized || !payroll.AccountCreated)
                continue;

            if (!payroll.InitialFunded && _timing.CurTime >= payroll.InitialFundTime)
            {
                FundStationPool((uid, payroll));
                payroll.InitialFunded = true;
                Dirty(uid, payroll);
            }

            // only do the full station payout if its been long enough.
            if (_timing.CurTime < payroll.NextPayout)
                continue;

            RunCycle((uid, payroll));
            payroll.NextPayout = _timing.CurTime + payroll.PayoutInterval;
            Dirty(uid, payroll);
        }
    }

    private void FundStationPool(Entity<StationPayrollComponent> station)
    {
        if (!_banking.TryGetAccount(station.Comp.StationAccount, out var stationAccount))
            return;

        var eligible = 0;
        var query = EntityQueryEnumerator<BankAccountComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (!BelongsToStation(uid, station.Owner) || comp.AccountNumber == station.Comp.StationAccount)
                continue;
            if (!ShouldWithhold(station.Owner, comp, out _))
                eligible++; // only pay the station for crew that is nice :)
        }

        var funding = station.Comp.BaseFunding + station.Comp.PerCrewFunding * eligible;
        _banking.SetAccountBalance(station.Comp.StationAccount, stationAccount.Value.Comp.Balance + funding);
    }

    private void RunCycle(Entity<StationPayrollComponent> station)
    {
        if (!_banking.TryGetAccount(station.Comp.StationAccount, out _))
            return;

        // funds the station for the cycle
        FundStationPool(station);

        // pay everyone!!!
        var query = EntityQueryEnumerator<BankAccountComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (!BelongsToStation(uid, station.Owner) || comp.AccountNumber == station.Comp.StationAccount)
                continue;
            if (comp.Salary <= 0)
                continue;

            if (ShouldWithhold(station.Owner, comp, out var reason))
            {
                _banking.LogWithheld(comp.AccountNumber, reason);
                continue;
            }

            // Inferus: stamp the pay time only on a successful transfer, so economy_payday can
            // tell the account was paid this cycle and refuse to pay it again.
            if (_banking.TryMakeTransaction(station.Comp.StationAccount, comp.AccountNumber, comp.Salary, Loc.GetString("nanobank-salary-reason"), senderNameOverride: GetSalarySenderName(comp))) // Inferus: inlined the reason - the funky timecards variant (GetSalaryReason) is not ported
                comp.LastSalaryPay = _timing.CurTime;
            Dirty(uid, comp);
        }
    }

    /// <summary>
    /// Inferus: resolves the sender name shown on a salary transaction. Each department has a
    /// lore sender string (inferus-economy-salary-sender-&lt;department&gt;); anything unknown
    /// falls back to the generic Aetheris Dynamics sender.
    /// </summary>
    private string GetSalarySenderName(BankAccountComponent comp)
    {
        if (comp.Department.Length != 0
            && Loc.TryGetString($"inferus-economy-salary-sender-{comp.Department.ToLowerInvariant()}", out var sender)
            && sender is { })
            return sender;

        return Loc.GetString("inferus-economy-salary-sender");
    }

    /// <summary>
    /// Inferus: pays a single account's salary right now, for the economy_payday admin command.
    /// Mirrors the scheduled cycle's rules: pays out of the account's station payroll pool,
    /// respects the suspension/wanted withhold rules, and refuses when the account was already
    /// paid within the current payout interval so the command can't be spammed for extra salary.
    /// </summary>
    public bool TryPaySalaryNow(Entity<BankAccountComponent> account, out PaydayResult result, out string withheldReason)
    {
        result = PaydayResult.Failed;
        withheldReason = string.Empty;

        // the account is parented to its station at creation; that station's payroll entity
        // owns the pool the salary is paid out of
        var station = _xform.GetParentUid(account.Owner);
        if (!station.IsValid() || !TryComp<StationPayrollComponent>(station, out var payroll))
        {
            result = PaydayResult.NoStation;
            return false;
        }

        if (account.Comp.Salary <= 0)
        {
            result = PaydayResult.NoSalary;
            return false;
        }

        // RunCycle stamps LastSalaryPay on every successful cycle payment, so this also catches
        // accounts the scheduled cycle already paid since the interval started
        if (_timing.CurTime - account.Comp.LastSalaryPay < payroll.PayoutInterval)
        {
            result = PaydayResult.AlreadyPaid;
            return false;
        }

        if (ShouldWithhold(station, account.Comp, out withheldReason))
        {
            _banking.LogWithheld(account.Comp.AccountNumber, withheldReason);
            result = PaydayResult.Withheld;
            return false;
        }

        if (!_banking.TryGetAccount(payroll.StationAccount, out var stationAccount)
            || stationAccount.Value.Comp.Balance < account.Comp.Salary)
        {
            result = PaydayResult.NoFunds;
            return false;
        }

        if (!_banking.TryMakeTransaction(payroll.StationAccount, account.Comp.AccountNumber, account.Comp.Salary, Loc.GetString("nanobank-salary-reason"), senderNameOverride: GetSalarySenderName(account.Comp)))
        {
            result = PaydayResult.Failed;
            return false;
        }

        account.Comp.LastSalaryPay = _timing.CurTime;
        Dirty(account);
        result = PaydayResult.Paid;
        return true;
    }

    // pay is withheld for manually-suspended accounts and for wanted/detained crew
    private bool ShouldWithhold(EntityUid station, BankAccountComponent comp, out string reason)
    {
        if (comp.Status == PaymentStatus.Suspended)
        {
            reason = comp.StatusReason.Length != 0
                ? Loc.GetString("nanobank-withheld-reason", ("reason", comp.StatusReason))
                : Loc.GetString("nanobank-withheld");
            return true;
        }

        if (comp.StationRecordId != 0)
        {
            var key = new StationRecordKey(comp.StationRecordId, station);
            if (_records.TryGetRecord<CriminalRecord>(key, out var crim)
                && crim.Status is SecurityStatus.Wanted or SecurityStatus.Detained)
            {
                var status = Loc.GetString(crim.Status == SecurityStatus.Wanted
                    ? "nanobank-withheld-wanted"
                    : "nanobank-withheld-detained");
                reason = Loc.GetString("nanobank-withheld-reason", ("reason", status));
                return true;
            }
        }

        reason = string.Empty;
        return false;
    }

    private bool BelongsToStation(EntityUid account, EntityUid station)
    {
        return _xform.GetParentUid(account) == station;
    }
}

/// <summary>
/// Inferus: outcome of an on-demand salary payment (economy_payday), so the admin command
/// can explain why a payment was refused.
/// </summary>
public enum PaydayResult
{
    Paid,
    Withheld,
    NoSalary,
    AlreadyPaid,
    NoStation,
    NoFunds,
    Failed,
}
