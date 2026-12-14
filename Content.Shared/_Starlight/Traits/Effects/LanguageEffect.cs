using Content.Shared._DV.Traits.Effects;
using Content.Shared._Starlight.Language;
using Content.Shared._Starlight.Language.Systems;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Traits.Effects;

/// <summary>
/// Adds or removes intrinsic spoken and understood languages when a trait is applied.
/// </summary>
public sealed partial class LanguageEffect : IBaseTraitEffect
{
    [DataField]
    public List<ProtoId<LanguagePrototype>> LanguagesSpoken = [];

    [DataField]
    public List<ProtoId<LanguagePrototype>> LanguagesUnderstood = [];

    [DataField]
    public List<ProtoId<LanguagePrototype>> RemoveLanguagesSpoken = [];

    [DataField]
    public List<ProtoId<LanguagePrototype>> RemoveLanguagesUnderstood = [];

    /// <summary>
    /// Makes this effect select the language as the speaker's active language after applying it.
    /// </summary>
    [DataField]
    public bool SetAsCurrent;

    public void Apply(TraitEffectContext ctx)
    {
        if (!ctx.EntMan.EntitySysManager.TryGetEntitySystem<SharedLanguageSystem>(out var language))
            return;

        foreach (var id in RemoveLanguagesSpoken)
            language.RemoveLanguage(ctx.Player, id, removeSpoken: true, removeUnderstood: false);

        foreach (var id in RemoveLanguagesUnderstood)
            language.RemoveLanguage(ctx.Player, id, removeSpoken: false, removeUnderstood: true);

        foreach (var id in LanguagesSpoken)
            language.AddLanguage(ctx.Player, id, addSpoken: true, addUnderstood: false);

        foreach (var id in LanguagesUnderstood)
            language.AddLanguage(ctx.Player, id, addSpoken: false, addUnderstood: true);

        if (SetAsCurrent && LanguagesSpoken.Count > 0)
            language.SetLanguage(ctx.Player, LanguagesSpoken[0]);
    }
}
