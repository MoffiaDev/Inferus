using Content.Shared.NPC.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.NullSpace;

/// <summary>
/// The entity is phased out of realspace into nullspace, so it's invisible, intangible, and unable to interact with realspace
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class NullSpaceComponent : Component
{
    /// <summary>
    /// NPC factions suppressed while phased out, restored on unphase.
    /// </summary>
    public List<ProtoId<NpcFactionPrototype>> SuppressedFactions = new();

    /// <summary>
    /// Whether the entity already had stealth from another source when it phased out.
    /// Pre-existing stealth is left untouched and must not be removed on unphase.
    /// </summary>
    public bool HadStealth;
}
