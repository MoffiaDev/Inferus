using Content.Shared.Atmos;
using Content.Shared._Triad.Atmos;
using Robust.Shared.Audio;

namespace Content.Server.Atmos.Components;

// The radiator body couples both pipe nets and the tile environment; all
// exchange is temperature-driven.
public sealed partial class HeatExchangerComponent
{
    /// <summary>
    /// Temperature of the radiator body itself (fins and shell), K. Both pipe
    /// nets and the environment exchange heat with this. Drives the glow bucket
    /// and the contact hazard.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    [DataField("bodyTemperature")]
    public float BodyTemperature = Atmospherics.T20C;

    /// <summary>
    /// Heat capacity of the radiator body (J/K). Larger = more lag between gas
    /// temperature and body temperature (and glow).
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    [DataField("bodyHeatCapacity")]
    public float BodyHeatCapacity = 2500f;

    /// <summary>
    /// Gas-to-body conductance at rated flow (J/K/sec). Forced convection:
    /// actual conductance scales between <see cref="StaticConductanceFloor"/>
    /// and 1x with flow through the device.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    [DataField("pipeConductance")]
    public float PipeConductance = 8000f;

    /// <summary>
    /// Fraction of <see cref="PipeConductance"/> available at zero flow
    /// (natural convection).
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    [DataField("staticConductanceFloor")]
    public float StaticConductanceFloor = 0.1f;

    /// <summary>
    /// Flow (mol/sec) at which gas-to-body conductance reaches full strength.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    [DataField("ratedFlow")]
    public float RatedFlow = 10f;

    /// <summary>
    /// Cap on the environment-density multiplier applied to the convection
    /// coefficient, so extreme-pressure rooms don't scale K absurdly.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    [DataField("maxDensityFactor")]
    public float MaxDensityFactor = 5f;

    /// <summary>
    /// Body-to-body conductance (J/K/sec) toward a radiator directly connected
    /// on a port. Lets arrays share thermal mass.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    [DataField("bodyLinkConductance")]
    public float BodyLinkConductance = 800f;

    /// <summary>
    /// Radiator directly connected on the inlet port, if any. Runtime cache.
    /// </summary>
    [ViewVariables]
    public EntityUid? InletNeighbor;

    /// <summary>
    /// Radiator directly connected on the outlet port, if any. Runtime cache.
    /// </summary>
    [ViewVariables]
    public EntityUid? OutletNeighbor;

    /// <summary>
    /// Last connection state pushed to appearance; dirty-on-change only.
    /// </summary>
    [ViewVariables]
    public RadiatorConnectionState ConnectionState = RadiatorConnectionState.Isolated;

    /// <summary>
    /// Current quantized thermal bucket of the body.
    /// </summary>
    [ViewVariables]
    public RadiatorThermalBucket Bucket = RadiatorThermalBucket.Neutral;

    /// <summary>
    /// Metallic creak played on bucket transitions (thermal expansion). Null disables.
    /// </summary>
    [DataField("creakSound")]
    public SoundSpecifier? CreakSound = new SoundCollectionSpecifier("RadiatorCreak")
    {
        Params = AudioParams.Default.WithVolume(-6f).WithVariation(0.125f),
    };

    /// <summary>
    /// Body-to-mob contact conductance (J/K/sec) for entities standing on the radiator.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    [DataField("contactConductance")]
    public float ContactConductance = 30f;

    /// <summary>
    /// Structural damage per second while white-hot, when the overheat cvar is enabled.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    [DataField("overheatDamagePerSecond")]
    public float OverheatDamagePerSecond = 5f;

    /// <summary>
    /// Entities currently standing on the radiator, maintained by step-trigger events.
    /// </summary>
    [ViewVariables]
    public readonly HashSet<EntityUid> Standing = new();
}
