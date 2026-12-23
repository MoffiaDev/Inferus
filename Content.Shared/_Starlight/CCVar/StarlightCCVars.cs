using Robust.Shared.Configuration;

namespace Content.Shared._Starlight.CCVar;

[CVarDefs]
public sealed partial class StarlightCCVars
{
    public static readonly CVarDef<bool> DisableLoadMapRule =
        CVarDef.Create("starlight.loadmaprule.disable", false, CVar.SERVERONLY);
}
