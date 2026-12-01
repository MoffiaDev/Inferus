using System.Linq;
using Content.Server.Atmos.Components;
using Content.Server.NodeContainer.Nodes;
using Content.Shared.Atmos;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.StepTrigger.Systems;
using Content.Shared.Temperature.Components;
using Content.Shared.Temperature.Systems;
using Content.Shared._Triad.Atmos;
using Content.Shared._Triad.CCVar;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.Atmos.EntitySystems;

public sealed partial class HeatExchangerSystem
{
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedTemperatureSystem _temperature = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedPointLightSystem _pointLight = default!;

    private static readonly ProtoId<DamageTypePrototype> StructuralDamage = "Structural";

    // Bucket boundaries (K), index i is the floor of bucket i+1 in
    // RadiatorThermalBucket order: glow onset is the Draper point (798 K),
    // colour floors from Chapman's Workshop Technology. Good to about +/-50 K.
    private static readonly float[] BucketBoundaries = { 200f, 798f, 1088f, 1255f, 1366f, 1588f };

    // Deadband so a body temperature hovering on a boundary doesn't flap the bucket.
    private const float BucketHysteresis = 3f;

    // Odds that a bucket transition actually creaks.
    private const float CreakChance = 0.25f;

    // Contact-hazard thresholds (K), decoupled from the glow ladder: metal
    // burns skin long before it glows.
    private const float HazardHotThreshold = 450f;
    private const float HazardColdThreshold = 200f;

    private bool _overheatDamage;

    private void InitializeTriad()
    {
        SubscribeLocalEvent<HeatExchangerComponent, StepTriggerAttemptEvent>(OnStepTriggerAttempt);
        SubscribeLocalEvent<HeatExchangerComponent, StepTriggeredOnEvent>(OnStepOn);
        SubscribeLocalEvent<HeatExchangerComponent, StepTriggeredOffEvent>(OnStepOff);
        SubscribeLocalEvent<HeatExchangerComponent, AnchorStateChangedEvent>(OnAnchorChanged);

        Subs.CVar(_cfg, TriadCCVars.RadiatorOverheatDamage, v => _overheatDamage = v, true);
    }

    private static bool IsHazardTemperature(HeatExchangerComponent comp)
        => comp.BodyTemperature >= HazardHotThreshold || comp.BodyTemperature <= HazardColdThreshold;

    private void OnStepTriggerAttempt(EntityUid uid, HeatExchangerComponent comp, ref StepTriggerAttemptEvent args)
    {
        if (IsHazardTemperature(comp))
            args.Continue = true;
    }

    private void OnStepOn(EntityUid uid, HeatExchangerComponent comp, ref StepTriggeredOnEvent args)
    {
        comp.Standing.Add(args.Tripper);
    }

    private void OnStepOff(EntityUid uid, HeatExchangerComponent comp, ref StepTriggeredOffEvent args)
    {
        comp.Standing.Remove(args.Tripper);
    }

    /// <summary>
    /// Recompute which ports connect directly to another radiator and push the
    /// sprite state on change.
    /// </summary>
    private void UpdateLinks(EntityUid uid, HeatExchangerComponent comp, PipeNode inlet, PipeNode outlet)
    {
        comp.InletNeighbor = FindRadiatorNeighbor(uid, inlet);
        comp.OutletNeighbor = FindRadiatorNeighbor(uid, outlet);

        var state = (comp.InletNeighbor, comp.OutletNeighbor) switch
        {
            (null, null) => RadiatorConnectionState.Isolated,
            (null, not null) => RadiatorConnectionState.CapIn,
            (not null, null) => RadiatorConnectionState.CapOut,
            _ => RadiatorConnectionState.Middle,
        };

        if (state == comp.ConnectionState)
            return;

        comp.ConnectionState = state;
        _appearance.SetData(uid, RadiatorVisuals.Connections, state);
    }

    private EntityUid? FindRadiatorNeighbor(EntityUid uid, PipeNode port)
    {
        foreach (var node in port.ReachableNodes)
        {
            if (node.Owner != uid && HasComp<HeatExchangerComponent>(node.Owner))
                return node.Owner;
        }

        return null;
    }

    private void OnAnchorChanged(EntityUid uid, HeatExchangerComponent comp, ref AnchorStateChangedEvent args)
    {
        if (args.Anchored)
            return; // links rebuild on the next atmos update

        comp.InletNeighbor = null;
        comp.OutletNeighbor = null;

        // An unanchored radiator stops exchanging entirely, so drop it to the unlit bucket.
        if (comp.Bucket != RadiatorThermalBucket.Neutral)
        {
            comp.Bucket = RadiatorThermalBucket.Neutral;
            _appearance.SetData(uid, RadiatorVisuals.Bucket, RadiatorThermalBucket.Neutral);
        }

        if (comp.ConnectionState == RadiatorConnectionState.Isolated)
            return;

        comp.ConnectionState = RadiatorConnectionState.Isolated;
        _appearance.SetData(uid, RadiatorVisuals.Connections, RadiatorConnectionState.Isolated);
    }

    /// <summary>
    /// Newton's-law contact transfer between the radiator body and mobs
    /// standing on it. Feeds body temperature, never direct damage.
    /// </summary>
    private void ContactHazard(HeatExchangerComponent comp, float dt)
    {
        if (comp.Standing.Count == 0 || !IsHazardTemperature(comp))
            return;

        // Snapshot: standers can be deleted without a step-off event.
        foreach (var mob in comp.Standing.ToArray())
        {
            if (Deleted(mob) || !TryComp<TemperatureComponent>(mob, out var temp))
            {
                comp.Standing.Remove(mob);
                continue;
            }

            var dT = comp.BodyTemperature - temp.Temperature;
            var dE = comp.ContactConductance * dT * dt;
            _temperature.ChangeHeat(mob, dE);
            comp.BodyTemperature -= dE / comp.BodyHeatCapacity;
        }
    }

    /// <summary>
    /// Sustained white-hot operation slowly destroys the radiator. Cvar-gated.
    /// </summary>
    private void OverheatDamage(EntityUid uid, HeatExchangerComponent comp, float dt)
    {
        if (!_overheatDamage || comp.Bucket < RadiatorThermalBucket.White)
            return;

        var damage = new DamageSpecifier();
        damage.DamageDict[StructuralDamage] = FixedPoint2.New(comp.OverheatDamagePerSecond * dt);
        _damageable.TryChangeDamage(uid, damage, ignoreResistances: true);
    }

    /// <summary>
    /// Recompute the thermal bucket with hysteresis; on change, update
    /// appearance, the resting light and play the thermal-expansion creak.
    /// </summary>
    private void UpdateBucket(EntityUid uid, HeatExchangerComponent comp)
    {
        var current = comp.Bucket;
        var up = ComputeBucket(comp.BodyTemperature - BucketHysteresis);
        var down = ComputeBucket(comp.BodyTemperature + BucketHysteresis);
        var next = current;
        if (up > current)
            next = up;
        else if (down < current)
            next = down;

        if (next == current)
            return;

        comp.Bucket = next;
        _appearance.SetData(uid, RadiatorVisuals.Bucket, next);

        SetGlowLight(uid, next);

        if (comp.CreakSound != null && _random.Prob(CreakChance))
            _audio.PlayPvs(comp.CreakSound, uid);
    }

    /// <summary>
    /// Write the bucket's resting light values. PointLight is networked and
    /// server-authoritative, so the client alone cannot keep a radiator lit.
    /// Only called on a bucket change, so nothing dirties per tick.
    /// </summary>
    private void SetGlowLight(EntityUid uid, RadiatorThermalBucket bucket)
    {
        if (!_pointLight.TryGetLight(uid, out var light))
            return;

        if (!RadiatorGlowRamp.IsLit(bucket))
        {
            _pointLight.SetEnabled(uid, false, light);
            return;
        }

        var (tint, energy, radius) = RadiatorGlowRamp.Get(bucket);
        _pointLight.SetColor(uid, RadiatorGlowRamp.ToLightColor(tint), light);
        _pointLight.SetEnergy(uid, energy, light);
        _pointLight.SetRadius(uid, radius, light);
        _pointLight.SetEnabled(uid, true, light);
    }

    private static RadiatorThermalBucket ComputeBucket(float temperature)
    {
        byte bucket = 0;
        foreach (var boundary in BucketBoundaries)
        {
            if (temperature < boundary)
                break;
            bucket++;
        }
        return (RadiatorThermalBucket) bucket;
    }

    /// <summary>
    /// Newton's-law heat exchange between a pipe net's gas and the radiator
    /// body. Closed-form exponential, never overshoots.
    /// </summary>
    private void ExchangeGasWithBody(HeatExchangerComponent comp, GasMixture gas, float conductance, float dt)
    {
        var cGas = _atmosphereSystem.GetHeatCapacity(gas, true);
        if (cGas < Atmospherics.MinimumHeatCapacity || comp.BodyHeatCapacity <= 0f)
            return;

        float TdivQ = 1f / cGas + 1f / comp.BodyHeatCapacity;
        float dT = gas.Temperature - comp.BodyTemperature;
        float dT2 = dT * MathF.Exp(-conductance * TdivQ * dt);
        float dE = (dT - dT2) / TdivQ;
        _atmosphereSystem.AddHeat(gas, -dE);
        comp.BodyTemperature += dE / comp.BodyHeatCapacity;
    }

    /// <summary>
    /// Newton's-law body-to-body exchange across one port link. The lower uid
    /// owns the pair so each link settles exactly once per update.
    /// </summary>
    private void ExchangeBodyWithNeighbor(EntityUid uid, HeatExchangerComponent comp, EntityUid? neighborUid, float dt)
    {
        if (neighborUid is not { } other || uid.CompareTo(other) >= 0)
            return;

        if (!TryComp<HeatExchangerComponent>(other, out var otherComp))
            return;

        if (comp.BodyHeatCapacity <= 0f || otherComp.BodyHeatCapacity <= 0f)
            return;

        var conductance = MathF.Min(comp.BodyLinkConductance, otherComp.BodyLinkConductance);
        if (conductance <= 0f)
            return;

        float TdivQ = 1f / comp.BodyHeatCapacity + 1f / otherComp.BodyHeatCapacity;
        float dT = comp.BodyTemperature - otherComp.BodyTemperature;
        float dT2 = dT * MathF.Exp(-conductance * TdivQ * dt);
        float dE = (dT - dT2) / TdivQ;
        comp.BodyTemperature -= dE / comp.BodyHeatCapacity;
        otherComp.BodyTemperature += dE / otherComp.BodyHeatCapacity;
    }
}
