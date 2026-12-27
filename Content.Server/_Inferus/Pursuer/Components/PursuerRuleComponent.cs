using Robust.Shared.ViewVariables;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Objectives.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._Inferus.Pursuer.Components;

/// <summary>
/// Runtime data and tuning for the Pursuer midround antagonist game rule.
/// See <see cref="PursuerRuleSystem"/>.
/// </summary>
[RegisterComponent, Access(typeof(PursuerRuleSystem))]
public sealed partial class PursuerRuleComponent : Component
{
    /// <summary>
    /// How long the Pursuer has before it destabilizes and acidifies.
    /// </summary>
    [DataField]
    public TimeSpan HuntDuration = TimeSpan.FromMinutes(8);

    /// <summary>
    /// When the Pursuer is further from its target than this, the hunt timer ticks faster.
    /// </summary>
    [DataField]
    public float FarDistanceThreshold = 30f;

    /// <summary>
    /// Multiplier applied to timer tick speed when the Pursuer is far from its target.
    /// </summary>
    [DataField]
    public float FarTimeMultiplier = 2f;

    /// <summary>
    /// Radius of FTL disruption placed around the hunted target.
    /// </summary>
    [DataField("ftlOuterRadius")]
    public float FTLOuterRadius = 64f;

    /// <summary>
    /// How long after the hunt ends (target killed or timer expired) the Pursuer takes before acidifying.
    /// </summary>
    [DataField]
    public TimeSpan AcidifyDelay = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Damage modifier set applied to the Pursuer when it is assigned.
    /// </summary>
    [DataField]
    public ProtoId<DamageModifierSetPrototype> DamageModifierSet = "Pursuer";

    /// <summary>
    /// The kill objective given to the Pursuer, naming its target.
    /// </summary>
    [DataField]
    public EntProtoId<ObjectiveComponent> KillObjective = "PursuerKillObjective";

    /// <summary>
    /// The Pursuer's mob entity, if assigned.
    /// </summary>
    [ViewVariables]
    public EntityUid? Pursuer;

    /// <summary>
    /// The hunted target's mob entity, if assigned.
    /// </summary>
    [ViewVariables]
    public EntityUid? Target;

    /// <summary>
    /// Time left on the hunt timer.
    /// </summary>
    [ViewVariables]
    public TimeSpan TimeRemaining;

    /// <summary>
    /// Countdown to acidifying the Pursuer once the hunt has ended.
    /// </summary>
    [ViewVariables]
    public TimeSpan AcidifyTimer;

    /// <summary>
    /// Current state of the hunt.
    /// </summary>
    [ViewVariables]
    public PursuerState State = PursuerState.Idle;
}

public enum PursuerState : byte
{
    /// <summary>No Pursuer has been assigned yet.</summary>
    Idle,
    /// <summary>The chase is on.</summary>
    Hunting,
    /// <summary>The target was killed; the Pursuer is winding up to acidify.</summary>
    TargetEliminated,
    /// <summary>The Pursuer was killed; the target escaped.</summary>
    Escaped,
    /// <summary>The timer ran out; the Pursuer is acidifying.</summary>
    Acidifying,
    /// <summary>The hunt is over.</summary>
    Done,
}