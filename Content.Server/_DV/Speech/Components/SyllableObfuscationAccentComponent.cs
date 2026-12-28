using Content.Shared._DV.Speech.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Server._DV.Speech.Components;

[RegisterComponent]
public sealed partial class SyllableObfuscationAccentComponent : Component
{
    // Inferus - DeltaV used a string field with PrototypeIdSerializer; Inferus' ProtoId<T> serializer handles this directly
    [DataField(required: true)]
    public ProtoId<SyllableObfuscationAccentPrototype> Accent = default!;
}
