using Robust.Shared.GameStates;

namespace Content.Shared._Inferus.Treatment;

/// <summary>
/// Which minigame a treatment item opens
/// </summary>
public enum TreatmentMinigameKind : byte
{
    /// <summary>Drag gauze around the limb, every lap is one sheet</summary>
    Gauze,

    /// <summary>Rub ointment into the burns on the limb, every covered set of burns is one use</summary>
    Ointment,
}

/// <summary>
/// Put on a treatment item to make using it start a treatment minigame
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class TreatmentMinigameComponent : Component
{
    /// <summary>
    /// Which minigame opens. The client reads this from the prototype to pick the control
    /// </summary>
    [DataField]
    public TreatmentMinigameKind Kind = TreatmentMinigameKind.Gauze;

    /// <summary>
    /// How much the hand of an untrained user shakes, 1 is the normal amount
    /// </summary>
    [DataField]
    public float Shake = 0.25f;

    /// <summary>
    /// A lap or step that comes in faster than this is not real and is ignored
    /// </summary>
    [DataField]
    public TimeSpan MinLapTime = TimeSpan.FromSeconds(0.05);

    // Server side state of the minigame that is open right now
    public EntityUid? User;
    public EntityUid? Target;
    public TimeSpan LastLap;
    public TimeSpan NextRefresh;
}

/// <summary>
/// Steadier hands make the hand of treatment minigames shake less, given by the Skilled Hands trait
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class SkilledHandsComponent : Component
{
    [DataField]
    public float ShakeMultiplier = 0.35f;
}
