using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Shared._DV.CosmicCult.Components;

[RegisterComponent]
[AutoGenerateComponentPause]
public sealed partial class CosmicPurifiableComponent : Component
{
    [DataField]
    public EntProtoId PurgeVFX = "CleanseEffectVFX";

    [DataField]
    public SoundSpecifier PurgeSound = new SoundPathSpecifier("/Audio/_DV/CosmicCult/cleanse_deconversion.ogg");

    // Inferus: marked as paused fields; Inferus RA0022 requires at least one [AutoPausedField] when
    // [AutoGenerateComponentPause] is set, and the cleanse timers should pause with the entity.
    [DataField, AutoPausedField]
    public TimeSpan CleanseTime = TimeSpan.FromSeconds(35);

    [DataField, AutoPausedField]
    public TimeSpan CleanseTimeChaplain = TimeSpan.FromSeconds(20);

    ///<summary>
    /// If true, only an entity with a BibleUserComponent can purge this entity
    ///</summary>
    [DataField]
    public bool BibleUserRequired;
}
