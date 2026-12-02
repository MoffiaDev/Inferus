using Content.Shared.Speech.Components;
using Content.Shared.Speech.Prototypes;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Inferus.Speech.Accents;

/// <summary>
/// Broken, halting speech of the Dune sawians, based on their dialogue in Casualties: Unknown.
/// "Fri-end... Dune find... Go-od fri-end!"
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class DuneAccentComponent : BaseAccentComponent
{
    /// <summary>
    /// Word replacements applied before the rest of the accent, e.g. I to Dune and you to friend.
    /// </summary>
    [DataField]
    public ProtoId<ReplacementAccentPrototype> Replacements = "dune";

    /// <summary>
    /// What Dunes call themselves. Always capitalized.
    /// </summary>
    [DataField]
    public LocId SelfName = "accent-dune-self";

    /// <summary>
    /// Comma separated list of words that are dropped entirely, like articles.
    /// </summary>
    [DataField]
    public LocId DroppedWords = "accent-dune-dropped-words";

    /// <summary>
    /// Chance for each long enough word to be broken into syllables.
    /// </summary>
    [DataField]
    public float HyphenChance = 0.6f;

    /// <summary>
    /// Words shorter than this are never broken.
    /// </summary>
    [DataField]
    public int MinHyphenLength = 4;

    /// <summary>
    /// Chance for a pause (an ellipsis) after each word.
    /// </summary>
    [DataField]
    public float PauseChance = 0.12f;

    /// <summary>
    /// Chance for an exclaimed message to start with a growl.
    /// </summary>
    [DataField]
    public float GrowlChance = 0.3f;

    /// <summary>
    /// Chance for any other message to start with a murmur.
    /// </summary>
    [DataField]
    public float MurmurChance = 0.1f;

    [DataField]
    public List<LocId> Growls = new()
    {
        "accent-dune-growl-1",
        "accent-dune-growl-2",
        "accent-dune-growl-3",
        "accent-dune-growl-4",
    };

    [DataField]
    public List<LocId> Murmurs = new()
    {
        "accent-dune-murmur-1",
        "accent-dune-murmur-2",
        "accent-dune-murmur-3",
    };
}
