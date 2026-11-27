// Batch 47: server-side output validation (see ai-output-validation.md).
// Never trust raw model output as an application command. Rejects unknown
// fields (via strict record shapes), oversized payloads, and script/URL abuse.

using System.Text.RegularExpressions;

namespace DentalLab.Application.AI;

public static class AiOutputValidator
{
    public static readonly Regex SafeIdPattern = new(@"^[A-Za-z0-9][A-Za-z0-9\-_:.]{0,199}$", RegexOptions.Compiled);
    private static readonly Regex ScriptPattern = new(@"<\s*(script|iframe|object|embed|form|style)[\s>]", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex JsUriPattern = new(@"javascript\s*:", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static string? Validate(AiGroundedAnswer answer, int maxAnswerChars = AiRedaction.DefaultMaxAnswerChars, int maxSources = AiRedaction.DefaultMaxSources)
    {
        if (answer is null) return "Answer is null.";
        if (!AiUseCases.IsKnown(answer.UseCase)) return $"Unknown use-case '{answer.UseCase}'.";
        if (string.IsNullOrWhiteSpace(answer.AnswerMarkdown)) return "Answer text is empty.";
        // Fail-closed clinical gate: directives are rejected in EVERY
        // composed/output text field, not just the answer body, so a model
        // cannot smuggle dosage instructions into follow-ups, limitations,
        // or warnings. Injection echoes in the answer are rejected too.
        if (AiClinicalGuard.ContainsDirective(answer.AnswerMarkdown)) return "Answer contains disallowed clinical directive.";
        if (AiClinicalGuard.ContainsInjection(answer.AnswerMarkdown)) return "Answer contains disallowed instruction override.";
        if (answer.AnswerMarkdown.Length > maxAnswerChars) return $"Answer exceeds {maxAnswerChars} chars.";
        if (ScriptPattern.IsMatch(answer.AnswerMarkdown)) return "Answer contains disallowed HTML/script markup.";
        if (JsUriPattern.IsMatch(answer.AnswerMarkdown)) return "Answer contains disallowed URI scheme.";
        if (answer.Sources.Count > maxSources) return $"Too many sources ({answer.Sources.Count} > {maxSources}).";
        foreach (var s in answer.Sources)
        {
            if (string.IsNullOrWhiteSpace(s.Kind) || s.Kind.Length > 64) return "Invalid source kind.";
            if (string.IsNullOrWhiteSpace(s.Id) || s.Id.Length > 200 || !SafeIdPattern.IsMatch(s.Id))
                return $"Invalid source id '{s.Id}'.";
            if (string.IsNullOrWhiteSpace(s.Label) || s.Label.Length > 300) return "Invalid source label.";
            if (ScriptPattern.IsMatch(s.Label) || JsUriPattern.IsMatch(s.Label)) return "Source label contains disallowed markup.";
        }
        if (answer.Limitations.Count > 20) return "Too many limitation entries.";
        foreach (var l in answer.Limitations)
        {
            if (string.IsNullOrWhiteSpace(l) || l.Length > 500) return "Invalid limitation entry.";
            if (ScriptPattern.IsMatch(l) || JsUriPattern.IsMatch(l)) return "Limitation contains disallowed markup.";
            if (AiClinicalGuard.ContainsDirective(l)) return "Limitation contains disallowed clinical directive.";
        }
        if (answer.FollowUp is not null && answer.FollowUp.Length > 500) return "Follow-up too long.";
        if (answer.FollowUp is not null && AiClinicalGuard.ContainsDirective(answer.FollowUp)) return "Follow-up contains disallowed clinical directive.";
        if (answer.HumanReviewWarning is not null && answer.HumanReviewWarning.Length > 500) return "Review warning too long.";
        if (answer.HumanReviewWarning is not null && AiClinicalGuard.ContainsDirective(answer.HumanReviewWarning)) return "Review warning contains disallowed clinical directive.";
        if (answer.Confidence is not null && answer.Confidence.Length > 120) return "Confidence too long.";
        if (answer.Confidence is not null && AiClinicalGuard.ContainsDirective(answer.Confidence)) return "Confidence contains disallowed clinical directive.";
        return null;
    }

    /// <summary>Guards enum-typed suggestion fields against invented values.</summary>
    public static bool IsAllowedValue(string? value, IReadOnlySet<string> allowed) =>
        value is not null && allowed.Contains(value);
}
