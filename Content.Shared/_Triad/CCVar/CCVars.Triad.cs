using Robust.Shared.Configuration;

namespace Content.Shared._Triad.CCVar;

[CVarDefs]
public sealed class TriadCCVars : CVars
{
    /// <summary>
    /// Whether radiators pushed into the top thermal bucket (white-hot) slowly
    /// take structural damage until they rupture. Off by default: the glow ramp
    /// and the contact burn already telegraph an overloaded fin. Turn it on to
    /// force players to spread load across an array.
    /// </summary>
    public static readonly CVarDef<bool> RadiatorOverheatDamage =
        CVarDef.Create("triad.radiator_overheat_damage", true, CVar.SERVERONLY);
}
