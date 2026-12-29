using Content.Server.Chat.Managers;
using Content.Shared.GameTicking.Events;
using Content.Server.Mind;
using Content.Shared._Inferus.CCVar;
using Content.Shared._Inferus.Economy;
using Content.Shared.Chat;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Roles;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Inferus.Economy;

/// <summary>
/// Pays a periodic salary in credits to every living character, based on their jobs.
/// Loosely based on the Starlight fork's SalarySystem
/// (https://github.com/ss14Starlight/space-station-14), stripped of its NullLink role bonuses
/// and reworked for per-character balances.
/// </summary>
public sealed partial class InferusSalarySystem : EntitySystem
{
    [Dependency] private CharacterBalanceSystem _balances = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private MindSystem _mind = default!;
    [Dependency] private SharedRoleSystem _roles = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;

    private static readonly ProtoId<InferusSalariesPrototype> DefaultSalaries = "default";

    /// <summary>How often the payout check runs, in seconds.</summary>
    private const float CheckInterval = 2f;

    private readonly Dictionary<ICommonSession, TimeSpan> _lastSalary = [];
    private float _accumulator;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<RoundStartingEvent>(_ => _lastSalary.Clear());
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (!_cfg.GetCVar(InferusCCVars.EconomySalaryEnabled))
            return;

        _accumulator += frameTime;
        if (_accumulator < CheckInterval)
            return;
        _accumulator = 0;

        if (!_prototypes.TryIndex(DefaultSalaries, out var salaries))
            return;

        var interval = TimeSpan.FromSeconds(Math.Max(1f, _cfg.GetCVar(InferusCCVars.EconomySalaryInterval)));
        var multiplier = _cfg.GetCVar(InferusCCVars.EconomySalaryMultiplier);
        var now = _timing.CurTime;

        foreach (var session in _players.Sessions)
        {
            if (session.Status != SessionStatus.InGame)
                continue;

            if (_lastSalary.TryGetValue(session, out var last))
            {
                if (now - last < interval)
                    continue;
            }
            else
            {
                // First check for this session: start the clock instead of paying instantly.
                _lastSalary[session] = now;
                continue;
            }

            if (PaySalary(session, salaries, multiplier))
                _lastSalary[session] = now;
        }
    }

    /// <summary>
    /// Runs one payout cycle for a session. Returns false when the balance is not loaded yet,
    /// in which case the cycle is retried on the next check instead of waiting a full interval.
    /// </summary>
    private bool PaySalary(ICommonSession session, InferusSalariesPrototype salaries, float multiplier)
    {
        if (session.AttachedEntity is not { } mob)
            return true;

        // Nobody gets paid for being dead or unable to work.
        if (TryComp<MobStateComponent>(mob, out var state) && state.CurrentState != MobState.Alive)
            return true;

        if (!_mind.TryGetMind(session.UserId, out var mindId, out _) || mindId is not { })
            return true;

        if (!_balances.TryGetBalance(session, out _))
            return false;

        foreach (var role in _roles.MindGetAllRoleInfo(mindId.Value))
        {
            if (!salaries.Jobs.TryGetValue(role.Prototype, out var baseSalary))
                continue;

            var amount = (int)Math.Ceiling(baseSalary * multiplier);
            if (amount <= 0)
                continue;

            _balances.TryUpdateBalance(session, amount);

            var department = GetPayrollDepartment(role.Prototype);
            var senderKey = department is { } dept && SalarySenderKeys.TryGetValue(dept.ID, out var keyed)
                ? keyed
                : "inferus-economy-salary-sender";
            var sender = Loc.GetString(senderKey);
            var message = Loc.GetString("inferus-economy-salary-message", ("amount", amount), ("sender", sender));
            var wrappedMessage = Loc.GetString("inferus-economy-salary-wrapped-message",
                ("amount", amount), ("sender", sender));
            // Inferus - lore: the pay message picks up the paying department's color.
            _chat.ChatMessageToOne(ChatChannel.Notifications, message, wrappedMessage,
                default, false, session.Channel, department?.Color ?? Color.FromHex("#57A3F7"));
        }

        return true;
    }

    /// <summary>
    /// Inferus lore: the payroll office that sends each department's salary message.
    /// Departments without an entry fall back to the generic Aetheris Dynamics sender.
    /// </summary>
    private static readonly Dictionary<string, string> SalarySenderKeys = new()
    {
        ["CentralCommand"] = "inferus-economy-salary-sender-centralcommand",
        ["Command"] = "inferus-economy-salary-sender-command",
        ["Security"] = "inferus-economy-salary-sender-security",
        ["Medical"] = "inferus-economy-salary-sender-medical",
        ["Engineering"] = "inferus-economy-salary-sender-engineering",
        ["Science"] = "inferus-economy-salary-sender-science",
        ["Logistics"] = "inferus-economy-salary-sender-logistics",
        ["Service"] = "inferus-economy-salary-sender-service",
    };

    /// <summary>
    /// Inferus - finds the department that pays for a job: its primary department if it has one,
    /// otherwise the highest-weighted department it belongs to (Command is never primary, so e.g.
    /// the Chief Engineer is paid by Engineering, not Command).
    /// </summary>
    private DepartmentPrototype? GetPayrollDepartment(ProtoId<JobPrototype> job)
    {
        DepartmentPrototype? best = null;
        foreach (var department in _prototypes.EnumeratePrototypes<DepartmentPrototype>())
        {
            if (!department.Roles.Contains(job))
                continue;

            if (best is null
                || (department.Primary && !best.Primary)
                || (department.Primary == best.Primary && department.Weight > best.Weight))
                best = department;
        }

        return best;
    }
}