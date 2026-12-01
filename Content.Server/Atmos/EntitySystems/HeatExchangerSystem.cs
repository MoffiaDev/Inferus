using Content.Server.Atmos.Components;
using Content.Server.NodeContainer.EntitySystems;
using Content.Server.NodeContainer.Nodes;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.CCVar;
using Robust.Shared.Configuration;

namespace Content.Server.Atmos.EntitySystems;

public sealed partial class HeatExchangerSystem : EntitySystem
{
    [Dependency] private AtmosphereSystem _atmosphereSystem = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private NodeContainerSystem _nodeContainer = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    float tileLoss;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<HeatExchangerComponent, AtmosDeviceUpdateEvent>(OnAtmosUpdate);

        // Getting CVars is expensive, don't do it every tick
        Subs.CVar(_cfg, CCVars.SuperconductionTileLoss, CacheTileLoss, true);

        InitializeTriad(); // Inferus
    }

    private void CacheTileLoss(float val)
    {
        tileLoss = val;
    }

    private void OnAtmosUpdate(EntityUid uid, HeatExchangerComponent comp, ref AtmosDeviceUpdateEvent args)
    {
        // make sure that the tile the device is on isn't blocked by a wall or something similar.
        if (args.Grid is {} grid
            && _transform.TryGetGridTilePosition(uid, out var tile)
            && _atmosphereSystem.IsTileAirBlockedCached(grid, tile))
        {
            return;
        }

        if (!_nodeContainer.TryGetNodes(uid, comp.InletName, comp.OutletName, out PipeNode? inlet, out PipeNode? outlet))
            return;

        var dt = args.dt;

        UpdateLinks(uid, comp, inlet, outlet); // Inferus

        // Let n = moles(inlet) - moles(outlet), really a Δn
        var P = inlet.Air.Pressure - outlet.Air.Pressure; // really a ΔP
        // Such that positive P causes flow from the inlet to the outlet.

        // We want moles transferred to be proportional to the pressure difference, i.e.
        // dn/dt = G*P

        // To solve this we need to write dn in terms of P. Since PV=nRT, dP/dn=RT/V.
        // This assumes that the temperature change from transferring dn moles is negligible.
        // Since we have P=Pi-Po, then dP/dn = dPi/dn-dPo/dn = R(Ti/Vi - To/Vo):
        float dPdn = Atmospherics.R * (outlet.Air.Temperature / outlet.Air.Volume + inlet.Air.Temperature / inlet.Air.Volume);

        // Multiplying both sides of the differential equation by dP/dn:
        // dn/dt * dP/dn = dP/dt = G*P * (dP/dn)
        // Which is a first-order linear differential equation with constant (heh...) coefficients:
        // dP/dt + kP = 0, where k = -G*(dP/dn).
        // This differential equation has a closed-form solution, namely:
        // Gas is moved unmodified and heat is
        // exchanged through the radiator body below. Guard dPdn against two empty nets (0/0 -> NaN).
        float n = 0f;
        if (dPdn > 0f)
        {
            float Pfinal = P * MathF.Exp(-comp.G * dPdn * dt);

            // Finally, back out n, the moles transferred in this tick:
            n = (P - Pfinal) / dPdn;

            if (n > 0)
                _atmosphereSystem.Merge(outlet.Air, inlet.Air.Remove(n));
            else if (n < 0)
                _atmosphereSystem.Merge(inlet.Air, outlet.Air.Remove(-n));
        }

        // Forced vs natural convection: gas-to-body conductance scales from the static floor up to
        // full strength with the flow through the device.
        var flowFactor = comp.RatedFlow > 0f
            ? Math.Clamp(MathF.Abs(n) / (comp.RatedFlow * dt), 0f, 1f)
            : 1f;
        var pipeConductance = comp.PipeConductance *
            (comp.StaticConductanceFloor + (1f - comp.StaticConductanceFloor) * flowFactor);

        ExchangeGasWithBody(comp, inlet.Air, pipeConductance, dt);
        ExchangeGasWithBody(comp, outlet.Air, pipeConductance, dt);

        var radTemp = Atmospherics.TCMB;

        var environment = _atmosphereSystem.GetContainingMixture(uid, true, true);
        bool hasEnv = false;
        float CEnv = 0f;
        float densityFactor = 0f; // Inferus
        if (environment != null)
        {
            CEnv = _atmosphereSystem.GetHeatCapacity(environment, true);
            hasEnv = CEnv >= Atmospherics.MinimumHeatCapacity && environment.TotalMoles > 0f;
            if (hasEnv)
            {
                radTemp = environment.Temperature;
                densityFactor = Math.Clamp(environment.Pressure / Atmospherics.OneAtmosphere, 0f, comp.MaxDensityFactor); // Inferus
            }
        }

        // How ΔT' scales in respect to heat transferred
        float TdivQ = 1f / comp.BodyHeatCapacity; // Inferus: was 1f / CXfer, the exchanging mass is now the radiator body
        // Since it's ΔT, also account for the environment's temperature change
        if (hasEnv)
            TdivQ += 1f / CEnv;

        // Radiation
        float dTR = comp.BodyTemperature - radTemp; // Inferus: was xfer.Temperature
        float dTRA = MathF.Abs(dTR);
        float a0 = tileLoss / MathF.Pow(Atmospherics.T20C, 4);
        // ΔT' = -kΔT^4, k = -ΔT'/ΔT^4
        float kR = comp.alpha * a0 * TdivQ;
        // Based on the fact that ((3t)^(-1/3))' = -(3t)^(-4/3) = -((3t)^(-1/3))^4, and ΔT' = -kΔT^4.
        float dT2R = dTR * MathF.Pow((1f + 3f * kR * dt * dTRA * dTRA * dTRA), -1f/3f);
        float dER = (dTR - dT2R) / TdivQ;
        comp.BodyTemperature -= dER / comp.BodyHeatCapacity; // Inferus: was AddHeat(xfer, -dER)
        if (hasEnv && environment != null)
        {
            _atmosphereSystem.AddHeat(environment, dER);

            // Convection

            // Positive dT is from pipe to surroundings
            float dT = comp.BodyTemperature - environment.Temperature; // Inferus: was xfer.Temperature
            // ΔT' = -kΔT, k = -ΔT' / ΔT
            float k = comp.K * densityFactor * TdivQ; // Inferus: density-scaled
            float dT2 = dT * MathF.Exp(-k * dt);
            float dE = (dT - dT2) / TdivQ;
            comp.BodyTemperature -= dE / comp.BodyHeatCapacity; // Inferus: was AddHeat(xfer, -dE)
            _atmosphereSystem.AddHeat(environment, dE);
        }

        // Inferus - Triad_Sector#538: arrays share body heat fin to fin, then update the visible thermal state
        ExchangeBodyWithNeighbor(uid, comp, comp.InletNeighbor, dt);
        ExchangeBodyWithNeighbor(uid, comp, comp.OutletNeighbor, dt);

        UpdateBucket(uid, comp);
        ContactHazard(comp, dt);
        OverheatDamage(uid, comp, dt);
    }
}
