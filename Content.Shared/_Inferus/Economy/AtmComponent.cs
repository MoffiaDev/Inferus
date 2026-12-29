using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Shared._Inferus.Economy;

/// <summary>
/// Marks an entity as an ATM
/// </summary>
[RegisterComponent]
public sealed partial class AtmComponent : Component
{
    /// <summary>
    /// The physical cash entity spawned when credits are withdrawn. Its own prototype so the
    /// credit economy never touches the base SpaceCash item.
    /// </summary>
    [DataField]
    public EntProtoId CashPrototype = "CreditCash";

    /// <summary>
    /// Sound played when credits are withdrawn as cash.
    /// </summary>
    [DataField]
    public SoundSpecifier? WithdrawSound;

    /// <summary>
    /// Sound played when cash is deposited into the balance.
    /// </summary>
    [DataField]
    public SoundSpecifier? DepositSound;

    /// <summary>
    /// Fraction of a cash deposit that the machine keeps as a fee. 0.1 = 10%.
    /// </summary>
    [DataField]
    public float DepositFee = 0.1f;

    /// <summary>
    /// Largest amount a single withdraw or transfer can move, as a sanity guard.
    /// </summary>
    [DataField]
    public int MaxTransaction = 100000;
}
