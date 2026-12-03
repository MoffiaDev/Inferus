using Content.Shared.Explosion;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Inferus.Sawians.Chip;

/// <summary>
/// A body carrying a sawian control chip, added and removed by the chip implant
/// </summary>
/// <remarks>
/// The chip reports ion storms, scans its owner's health, can't recognise mindshielded people,
/// and may detonate when its owner is converted into a revolutionary or a zombie. None of that works while an ion storm has it offline.
/// </remarks>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class ChippedComponent : Component
{
    /// <summary>
    /// The chip is offline until this time, after an ion storm.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan DisruptedUntil;

    /// <summary>
    /// Shortest time an ion storm knocks the chip offline for.
    /// </summary>
    [DataField]
    public TimeSpan MinDisruption = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Longest time an ion storm knocks the chip offline for.
    /// </summary>
    [DataField]
    public TimeSpan MaxDisruption = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Chance the chip arms itself when its owner is converted.
    /// </summary>
    [DataField]
    public float DetonationChance = 0.5f;

    /// <summary>
    /// How long the chip beeps between arming and detonating.
    /// </summary>
    [DataField]
    public TimeSpan DetonationDelay = TimeSpan.FromSeconds(5);

    /// <summary>
    /// When the armed chip detonates, or null if it isn't armed.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? DetonateAt;

    /// <summary>
    /// Whether the owner was a converted revolutionary at the last check, so the chip only reacts to new conversions.
    /// </summary>
    [DataField]
    public bool WasRevolutionary;

    /// <summary>
    /// When to next check whether the owner has been converted.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextConversionCheck;

    /// <summary>
    /// How often to check whether the owner has been converted.
    /// </summary>
    [DataField]
    public TimeSpan ConversionCheckInterval = TimeSpan.FromSeconds(1);

    [DataField]
    public SoundSpecifier ArmSound = new SoundPathSpecifier("/Audio/Machines/Nuke/angry_beep.ogg");

    [DataField]
    public SoundSpecifier DisruptSound = new SoundPathSpecifier("/Audio/Effects/sparks4.ogg");

    /// <summary>
    /// A weak blast, enough to hurt the body and anyone close, not to breach the station.
    /// </summary>
    [DataField]
    public ProtoId<ExplosionPrototype> ExplosionType = "Default";

    [DataField]
    public float ExplosionIntensity = 8f;

    [DataField]
    public float ExplosionSlope = 4f;

    [DataField]
    public float ExplosionMaxTileIntensity = 4f;

    /// <summary>
    /// What the chip shows mindshielded people as.
    /// </summary>
    [DataField]
    public LocId ObscuredName = "sawian-chip-obscured-name";
}
