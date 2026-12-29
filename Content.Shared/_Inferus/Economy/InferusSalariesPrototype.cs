using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Shared._Inferus.Economy;

/// <summary>
/// Salary table: how much credits each job pays per payout interval.
/// Loosely based on the Starlight fork's salaries (https://github.com/ss14Starlight/space-station-14).
/// </summary>
[Prototype]
public sealed partial class InferusSalariesPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// Salary per job prototype. Jobs that are not listed do not pay a salary.
    /// </summary>
    [DataField]
    public Dictionary<ProtoId<JobPrototype>, int> Jobs = new();
}