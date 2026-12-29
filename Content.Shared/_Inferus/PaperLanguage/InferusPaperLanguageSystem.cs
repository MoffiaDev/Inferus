using System;
using System.Linq;
using System.Text.RegularExpressions;
using Content.Shared._Starlight.Language;
using Content.Shared._Starlight.Language.Components;
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;

namespace Content.Shared._Inferus.PaperLanguage;

/// <summary>
/// lets writers put [language=X]...[/language] segments in writable paper text
/// </summary>
public sealed partial class InferusPaperLanguageSystem : EntitySystem
{
    // [language=id]content[/language]; the tag and the id are matched case-insensitively and the
    // content may span multiple lines.
    private static readonly Regex LanguageTagRegex = new(
        @"\[language=([^\[\]]+)\](.*?)\[/language\]",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Singleline);

    /// <summary>
    /// Rewrites every [language=X]...[/language] segment in <paramref name="text"/> according to
    /// <paramref name="writer"/>'s language knowledge. Tags themselves are removed.
    /// </summary>
    public string ProcessLanguageTags(string text, EntityUid writer)
    {
        if (!LanguageTagRegex.IsMatch(text))
            return text;

        return LanguageTagRegex.Replace(text, match =>
        {
            var content = match.Groups[2].Value;

            var language = FindLanguage(match.Groups[1].Value);
            if (language is null)
                return Loc.GetString("paper-language-illegible-message");

            // Known language: the writing goes through untouched. Unknown: scramble it with the
            // language's configured obfuscation, same method chat uses when a language is not understood.
            return KnowsLanguage(writer, language)
                ? content
                : language.Obfuscation.Obfuscate(content);
        });
    }

    // Prototype ids are case-sensitive, but writers will type [language=moffic], so fall back to
    // a case-insensitive scan before declaring the language nonexistent.
    private LanguagePrototype? FindLanguage(string id)
    {
        if (ProtoMan.TryIndex<LanguagePrototype>(id, out var proto))
            return proto;

        foreach (var candidate in ProtoMan.EnumeratePrototypes<LanguagePrototype>())
        {
            if (string.Equals(candidate.ID, id, StringComparison.OrdinalIgnoreCase))
                return candidate;
        }

        return null;
    }

    private bool KnowsLanguage(EntityUid writer, LanguagePrototype language)
    {
        if (!TryComp(writer, out LanguageKnowledgeComponent? knowledge))
            return false;

        return knowledge.Speaks.Any(p => p.Id == language.ID)
            || knowledge.Understands.Any(p => p.Id == language.ID);
    }
}
