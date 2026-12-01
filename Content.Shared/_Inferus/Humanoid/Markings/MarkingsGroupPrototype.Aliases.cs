using Robust.Shared.Prototypes;

namespace Content.Shared.Humanoid.Markings;

public sealed partial class MarkingsGroupPrototype
{
    /// <summary>
    /// other markings groups whose whitelisted markings this group may also use
    /// lets a species built on another species' body (e.g. the experiment on vulpkanin)
    /// share that species' markings without adding the new group to every marking's whitelist
    /// </summary>
    [DataField]
    public List<ProtoId<MarkingsGroupPrototype>> WhitelistAliases = new();
}
