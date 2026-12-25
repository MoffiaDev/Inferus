using Robust.Shared.Serialization;

namespace Content.Shared._Floof.Vore;

// settings sent from content.client to update components and to signal cvars have changed
[Serializable, NetSerializable]
public sealed class VoreSettingsChangedEvent : EntityEventArgs
{
    public Color StomachColor { get; set; }
    // Inferus - false means "use a darker version of the pred's blood color"
    public bool CustomColor { get; set; }
}

// to open the menu from content.server
[Serializable, NetSerializable]
public sealed class OpenVoreMenuEvent : EntityEventArgs {}