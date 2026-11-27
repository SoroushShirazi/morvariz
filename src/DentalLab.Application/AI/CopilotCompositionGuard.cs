// MP21 composition guard: a local language model may only rephrase the
// verified draft. Model prose is accepted only when every sentence is
// supported by the deterministic draft, the verified facts, or the source
// labels — and every number it mentions actually appears there. Anything else
// (an invented entity, a fabricated count, an echoed question) is rejected and
// the caller shows the deterministic grounded draft instead.

using System.Text.RegularExpressions;

namespace DentalLab.Application.AI;

public static class CopilotCompositionGuard
{
    private static readonly Regex SentenceSplit =
        new(@"(?<=[.!?؟۔])\s+|\r?\n+", RegexOptions.Compiled);

    private static readonly Regex UrlPattern =
        new(@"(https?://|www\.|/org/|/api/)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex IdentifierPattern =
        new(@"^[a-z0-9][a-z0-9._-]*\d[a-z0-9._-]*$", RegexOptions.Compiled);

    private static readonly Regex GuidPattern = new(
        @"\b[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\b",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly HashSet<string> Stopwords = new(StringComparer.Ordinal)
    {
        // English
        "a", "an", "and", "are", "as", "at", "be", "by", "for", "from", "has",
        "have", "in", "is", "it", "its", "of", "on", "or", "that", "the", "their",
        "there", "these", "this", "those", "to", "was", "were", "with", "will",
        "would", "can", "could", "may", "might", "should", "you", "your", "we",
        "our", "i", "not", "no", "do", "does", "did", "so", "than", "then",
        // Persian
        "و", "در", "به", "از", "که", "این", "آن", "است", "با", "برای", "را",
        "می", "شود", "شده", "شد", "شدن", "های", "ها", "یک", "هم", "یا", "اما",
        "اگر", "تا", "بر", "بین", "هر", "چه", "چی", "کدام", "چگونه", "کجا",
        "آیا", "نیز", "فقط", "دارد", "دارند", "دارد", "بود", "بودن", "خود",
        "شما", "ما", "من", "او", "آنها", "وجود",
        // Arabic
        "في", "من", "على", "إلى", "الى", "عن", "أن", "ان", "هو", "هي", "هذا",
        "هذه", "ذلك", "التي", "الذي", "مع", "لا", "ما", "هل", "كيف", "أين",
        "كان", "كانت", "يكون", "تم", "يتم", "و",
        // German
        "der", "die", "das", "und", "ist", "sind", "ein", "eine", "einen",
        "mit", "von", "zu", "im", "in", "auf", "für", "nicht", "kein", "keine",
        "wird", "werden", "hat", "haben", "dass", "oder", "auch", "es", "sie",
    };

    public static bool IsGrounded(
        string composed, string draft, string? title,
        IEnumerable<CopilotFact> facts, IEnumerable<CopilotSource> sources,
        out string? reason)
    {
        reason = null;
        if (string.IsNullOrWhiteSpace(composed)) { reason = "empty"; return false; }
        if (UrlPattern.IsMatch(composed) || GuidPattern.IsMatch(composed))
        {
            reason = "invented-link";
            return false;
        }

        var supportText = string.Join("\n",
            new[] { draft, title ?? string.Empty }
                .Concat(facts.SelectMany(f => new[] { f.Label, f.Value }))
                .Concat(sources.Select(s => s.Label)));
        var support = ContentTokens(supportText);
        var supportNumbers = AllNumbers(supportText);
        var supportLatin = LatinTokens(supportText);

        var sentences = SentenceSplit.Split(composed)
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .ToList();
        if (sentences.Count == 0) { reason = "empty"; return false; }

        foreach (var sentence in sentences)
        {
            foreach (var number in AllNumbers(sentence))
                if (!supportNumbers.Contains(number))
                {
                    reason = $"unsupported-number:{number}";
                    return false;
                }

            foreach (var identifier in LatinTokens(sentence))
            {
                if (!IdentifierPattern.IsMatch(identifier)) continue;
                if (supportLatin.Contains(identifier)) continue;
                reason = $"unsupported-entity:{identifier}";
                return false;
            }

            var tokens = ContentTokens(sentence);
            if (tokens.Count == 0)
            {
                // A pure number/punctuation sentence is allowed only when every
                // number was found in the support corpus above.
                if (AllNumbers(sentence).Count == 0) { reason = "unsupported-sentence"; return false; }
                continue;
            }

            var hits = tokens.Count(t => IsSupportedToken(t, support, supportLatin));
            var required = tokens.Count switch
            {
                <= 1 => 1,
                2 => 1,
                _ => (int)Math.Ceiling(tokens.Count * 0.6),
            };
            if (hits < required)
            {
                reason = $"unsupported-sentence:{hits}/{tokens.Count}";
                return false;
            }
        }

        return true;
    }

    private static bool IsSupportedToken(
        string token, HashSet<string> support, HashSet<string> supportLatin)
    {
        if (support.Contains(token)) return true;
        if (!IsLatin(token) || token.Length < 4) return false;
        // Latin plural/compound forms are allowed when the stem is in support.
        foreach (var candidate in supportLatin)
            if (candidate.Length >= 3
                && token.StartsWith(candidate, StringComparison.Ordinal)
                && token.Length - candidate.Length <= 3)
                return true;
        return false;
    }

    private static HashSet<string> ContentTokens(string text) =>
        Tokens(text).Where(t => !Stopwords.Contains(t) && t.Length > 0)
            .ToHashSet(StringComparer.Ordinal);

    private static HashSet<string> AllNumbers(string text) =>
        Tokens(text).Where(t => t.All(char.IsDigit) && t.Length <= 12)
            .ToHashSet(StringComparer.Ordinal);

    private static HashSet<string> LatinTokens(string text) =>
        Tokens(text).Where(IsLatin).ToHashSet(StringComparer.Ordinal);

    private static bool IsLatin(string token) =>
        token.Length > 0 && token.All(ch => ch is >= 'a' and <= 'z');

    private static List<string> Tokens(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return [];
        var normalized = new string(text.ToLowerInvariant()
            .Where(ch => ch is not ('\u200c' or '\u200d' or '\u0640'))
            .Select(NormalizeDigit)
            .ToArray());
        return Regex.Split(normalized, @"[^\p{L}\p{N}]+")
            .Where(t => t.Length > 0)
            .ToList();
    }

    private static char NormalizeDigit(char ch) => ch switch
    {
        >= '\u06f0' and <= '\u06f9' => (char)('0' + (ch - '\u06f0')),
        >= '\u0660' and <= '\u0669' => (char)('0' + (ch - '\u0660')),
        _ => ch,
    };
}
