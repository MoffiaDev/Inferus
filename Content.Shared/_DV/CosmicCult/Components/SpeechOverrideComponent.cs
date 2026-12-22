using Content.Shared.Chat.Prototypes;
using Content.Shared.Humanoid;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._DV.CosmicCult.Components;

/// <summary>
/// Component for overriding an entity's vocal sounds through equipment.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SpeechOverrideComponent : Component
{
    /// <summary>
    /// Sounds to assign to the entity equipping this item.
    /// </summary>
    [AutoNetworkedField, DataField]
    public Dictionary<Sex, ProtoId<EmoteSoundsPrototype>>? OverrideIDs = null;

    /// <summary>
    /// Entity's original sounds to use when the item is unequipped.
    /// </summary>
    [AutoNetworkedField, DataField]
    public ProtoId<EmoteSoundsPrototype>? StoredIDs = null; // Inferus: was Dictionary<Sex, ...>; Inferus VocalComponent has a single resolved EmoteSounds
}
