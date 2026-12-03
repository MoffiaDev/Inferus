using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Content.Shared.NameModifier.EntitySystems;
using Content.Shared.Random.Helpers;
using Content.Shared.Speech.EntitySystems;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Shared._Inferus.Speech.Accents;

/// <summary>
/// makes Dunes talk like they do in Casualties: Unknown
/// words broken into syllables ("fri-end", "per-son", "thin-g") and lots of trailing off, they a bit dumb. we're duned.
/// </summary>
public sealed partial class DuneAccentSystem : RelayAccentSystem<DuneAccentComponent>
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ReplacementAccentSystem _replacement = default!;
    [Dependency] private NameModifierSystem _nameModifier = default!;

    private const string Vowels = "aeiouyAEIOUY";

    private static readonly Regex WordRegex = new(@"[A-Za-z]+(?:'[A-Za-z]+)?", RegexOptions.Compiled);
    private static readonly Regex QuotedNameRegex = new("\"([^\"]+)\"", RegexOptions.Compiled);
    private static readonly Regex SelfRegex = new(@"\bdune\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex SpacesRegex = new(@" {2,}", RegexOptions.Compiled);
    private static readonly Regex SpaceBeforePunctuationRegex = new(@" +([,.!?])", RegexOptions.Compiled);
    private static readonly Regex AfterPauseRegex = new(@"(?<=\.\.\. )[a-z]", RegexOptions.Compiled);
    private static readonly Regex CommaRegex = new(@",+(?=\s|$)", RegexOptions.Compiled);
    private static readonly Regex StopRegex = new(@"(?<![.\d])\.(?!\.)(?=\s|$)", RegexOptions.Compiled);

    public override string Accentuate(string message, Entity<DuneAccentComponent>? ent = null)
    {
        var comp = ent?.Comp ?? new DuneAccentComponent();
        var random = ent.HasValue
            ? SharedRandomExtensions.PredictedRandom(_timing, GetNetEntity(ent.Value))
            : _random;

        var original = message;
        var startsUpper = message.Length > 0 && char.IsUpper(message.TrimStart().FirstOrDefault());

        // "I" -> "Dune", "you" -> "friend", "don't" -> "not"...
        message = _replacement.ApplyReplacements(message, comp.Replacements);

        var self = GetSelfName(comp, ent?.Owner);
        message = SelfRegex.Replace(message, m => !m.Value.Any(char.IsLower) ? self.ToUpperInvariant() : self);

        // Drop articles and other filler words.
        var dropped = Loc.GetString(comp.DroppedWords)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(w => w.ToLowerInvariant())
            .ToHashSet();
        message = WordRegex.Replace(message, m => dropped.Contains(m.Value.ToLowerInvariant()) ? string.Empty : m.Value);
        message = SpacesRegex.Replace(message, " ").Trim();
        message = SpaceBeforePunctuationRegex.Replace(message, "$1");

        if (message.Length == 0)
            return original;

        // Break words into syllables, and pause between some of them.
        var words = message.Split(' ');
        var builder = new StringBuilder(message.Length * 2);
        var capitalizeNext = false;
        for (var i = 0; i < words.Length; i++)
        {
            var word = words[i];

            // Words that are already broken up (like replacements) are left alone.
            if (!word.Contains('-'))
            {
                word = WordRegex.Replace(word, m =>
                    m.Length >= comp.MinHyphenLength && random.Prob(comp.HyphenChance) ? Hyphenate(m.Value) : m.Value);
            }

            if (capitalizeNext)
                word = Capitalize(word);
            capitalizeNext = false;

            builder.Append(word);

            var last = i == words.Length - 1;
            if (!last && word.Length > 0 && char.IsLetter(word[^1]) && random.Prob(comp.PauseChance))
            {
                builder.Append("...");
                capitalizeNext = true;
            }

            if (!last)
                builder.Append(' ');
        }

        message = builder.ToString();

        // Commas and full stops trail off.
        message = CommaRegex.Replace(message, "...");
        message = StopRegex.Replace(message, "...");
        if (char.IsLetterOrDigit(message[^1]))
            message += "...";

        if (startsUpper)
            message = Capitalize(message);

        // A new thought after every pause: "Fri-end... Hel-lo..."
        message = AfterPauseRegex.Replace(message, m => m.Value.ToUpperInvariant());

        // Growl when shouting, murmur otherwise.
        if (message.EndsWith('!'))
        {
            if (comp.Growls.Count > 0 && random.Prob(comp.GrowlChance))
                message = $"{Loc.GetString(random.Pick(comp.Growls))} {message}";
        }
        else if (comp.Murmurs.Count > 0 && random.Prob(comp.MurmurChance))
        {
            message = $"{Loc.GetString(random.Pick(comp.Murmurs))} {message}";
        }

        return message;
    }

    /// <summary>
    /// What this Dune calls themselves
    /// </summary>
    private string GetSelfName(DuneAccentComponent comp, EntityUid? uid)
    {
        if (uid is { } owner)
        {
            var match = QuotedNameRegex.Match(_nameModifier.GetBaseName(owner));
            if (match.Success)
            {
                var name = match.Groups[1].Value.Trim();
                if (name.Length > 0)
                    return name;
            }
        }

        return Loc.GetString(comp.SelfName);
    }

    /// <summary>
    /// Breaks a word in two the way Dunes do: "person" to "per-son", "table" to "ta-ble",
    /// "friend" to "fri-end", "thing" to "thin-g".
    /// Returns the word unchanged if there is nowhere sensible to break it.
    /// </summary>
    public static string Hyphenate(string word)
    {
        if (word.Contains('\''))
            return word;

        // Find the first vowel run. A leading y counts as a consonant ("yes").
        var start = -1;
        for (var i = 0; i < word.Length; i++)
        {
            if (IsVowel(word, i))
            {
                start = i;
                break;
            }
        }

        if (start < 0)
            return word;

        var end = start;
        while (end < word.Length && IsVowel(word, end))
            end++;

        // Count consonants until the next vowel.
        var next = end;
        while (next < word.Length && !IsVowel(word, next))
            next++;

        var consonants = next - end;
        int cut;
        if (next < word.Length)
        {
            // There is another vowel: split the consonants between the syllables.
            cut = consonants >= 2 ? end + 1 : end;

            // Keep blends like "bl" and "tr" together ("ta-ble"), but not doubled letters ("hel-lo").
            if (consonants == 2
                && char.ToLowerInvariant(word[end + 1]) is 'l' or 'r'
                && char.ToLowerInvariant(word[end]) != char.ToLowerInvariant(word[end + 1]))
            {
                cut = end;
            }
        }
        else if (end - start >= 2)
        {
            // One long vowel run and nothing after it but consonants: "fri-end", "goo-d".
            cut = start + 1 + (end - start - 1) / 2;
        }
        else if (consonants >= 2)
        {
            // Single vowel and a consonant cluster at the end: "thin-g", "than-k".
            cut = word.Length - 1;
        }
        else
        {
            return word;
        }

        if (cut <= 0 || cut >= word.Length)
            return word;

        return $"{word[..cut]}-{word[cut..]}";
    }

    private static bool IsVowel(string word, int index)
    {
        var c = word[index];
        if (c is 'y' or 'Y' && index == 0)
            return false;

        return Vowels.Contains(c);
    }

    private static string Capitalize(string text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            if (!char.IsLetter(text[i]))
                continue;

            return text[..i] + text.Substring(i, 1).ToUpperInvariant() + text[(i + 1)..]; // Substring, not char: char concatenation compiles to a span constructor the client sandbox forbids
        }

        return text;
    }
}
