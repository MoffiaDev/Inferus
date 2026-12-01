namespace Content.Shared.Humanoid.Markings;

public sealed partial class MarkingManager
{
    /// <summary>
    /// Whether the marking's group whitelist contains one of the group's <see cref="MarkingsGroupPrototype.WhitelistAliases"/>
    /// </summary>
    private static bool IsAliasWhitelisted(MarkingsGroupPrototype group, MarkingPrototype prototype)
    {
        if (prototype.GroupWhitelist == null)
            return false;

        foreach (var alias in group.WhitelistAliases)
        {
            if (prototype.GroupWhitelist.Contains(alias))
                return true;
        }

        return false;
    }
}
