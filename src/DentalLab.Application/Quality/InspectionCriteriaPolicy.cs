// Phase 35: deterministic acceptance-criteria evaluation. The criteria are
// organisation-supplied, versioned checklist items; this policy never invents a
// tolerance, unit or clinical requirement.

using System.Globalization;

namespace DentalLab.Application.Quality;

public sealed record ObservationSnapshot(
    string Item, string ObservedValue, string? Unit, string? Result, bool HasEvidence);

public static class CriterionStatus
{
    public const string Pass = "Pass";
    public const string Fail = "Fail";
    public const string Missing = "Missing";
    public const string Invalid = "Invalid";
    public const string Skipped = "Skipped";
}

public sealed record CriterionEvaluation(
    string Code, string Text, string Status, string? Message,
    string? ObservedValue, string? Unit, string? RecordedResult);

public sealed record InspectionCriteriaEvaluation(
    bool HasBlockingProblem, bool HasFailure,
    IReadOnlyList<CriterionEvaluation> Criteria,
    IReadOnlyList<string> Blockers);

public static class InspectionCriteriaPolicy
{
    /// <summary>Normalize Persian/Arabic digits and decimal separators for
    /// numeric criterion parsing while preserving the original display text.</summary>
    public static string NormalizeNumber(string value)
    {
        var chars = value.Trim().ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            chars[i] = chars[i] switch
            {
                >= '۰' and <= '۹' => (char)('0' + (chars[i] - '۰')),
                >= '٠' and <= '٩' => (char)('0' + (chars[i] - '٠')),
                '٫' => '.',
                '٬' => '\0',
                _ => chars[i]
            };
        }
        return new string(chars).Replace("\0", "");
    }

    public static InspectionCriteriaEvaluation Evaluate(
        IReadOnlyList<TemplateItem> items, IReadOnlyList<ObservationSnapshot> observations)
    {
        var results = new List<CriterionEvaluation>();
        var blockers = new List<string>();
        foreach (var item in items)
        {
            var key = item.Code ?? item.Text;
            var matches = observations.Where(o => Matches(o.Item, item)).ToList();
            if (matches.Count == 0)
            {
                var status = item.Required ? CriterionStatus.Missing : CriterionStatus.Skipped;
                if (item.Required) blockers.Add($"Required criterion '{key}' has no recorded result.");
                results.Add(new CriterionEvaluation(key, item.Text, status,
                    item.Required ? "No result was recorded." : null, null, null, null));
                continue;
            }
            var itemHasEvidence = matches.Any(m => m.HasEvidence);
            if (item.RequiresEvidence && !itemHasEvidence)
            {
                blockers.Add($"Criterion '{key}' requires evidence.");
                results.Add(new CriterionEvaluation(key, item.Text, CriterionStatus.Missing,
                    "Required evidence is missing.", matches[^1].ObservedValue,
                    matches[^1].Unit, matches[^1].Result));
                continue;
            }
            foreach (var observation in matches)
            {
                var evaluated = EvaluateOne(item, key, observation);
                results.Add(evaluated);
                if (evaluated.Status is CriterionStatus.Invalid or CriterionStatus.Missing)
                    blockers.Add($"Criterion '{key}': {evaluated.Message}");
            }
            if (matches.Count == 0 && item.Required)
                blockers.Add($"Required criterion '{key}' has no recorded result.");
        }
        return new InspectionCriteriaEvaluation(
            blockers.Count > 0,
            results.Any(r => r.Status == CriterionStatus.Fail),
            results, blockers.Distinct().ToList());
    }

    private static CriterionEvaluation EvaluateOne(TemplateItem item, string key,
        ObservationSnapshot observation)
    {
        var value = observation.ObservedValue?.Trim() ?? string.Empty;
        switch (item.ResultType.ToLowerInvariant())
        {
            case "numeric":
            {
                if (!decimal.TryParse(NormalizeNumber(value), NumberStyles.Number,
                        CultureInfo.InvariantCulture, out var measured))
                    return new CriterionEvaluation(key, item.Text, CriterionStatus.Invalid,
                        "Observed value is not a valid number in invariant decimal format.",
                        value, observation.Unit, observation.Result);
                if (string.IsNullOrWhiteSpace(item.Unit)
                    || !string.Equals(item.Unit.Trim(), observation.Unit?.Trim(),
                        StringComparison.OrdinalIgnoreCase))
                    return new CriterionEvaluation(key, item.Text, CriterionStatus.Invalid,
                        $"Unit must be '{item.Unit}'.", value, observation.Unit, observation.Result);
                var below = item.Min.HasValue && measured < item.Min.Value;
                var above = item.Max.HasValue && measured > item.Max.Value;
                var computed = below || above ? CriterionStatus.Fail : CriterionStatus.Pass;
                if (observation.Result is "Pass" or "Fail" && observation.Result != computed)
                    return new CriterionEvaluation(key, item.Text, CriterionStatus.Invalid,
                        "The recorded Pass/Fail result contradicts the measured value.",
                        value, observation.Unit, observation.Result);
                return new CriterionEvaluation(key, item.Text, computed,
                    below ? $"Below minimum {item.Min:0.####}." :
                    above ? $"Above maximum {item.Max:0.####}." : null,
                    value, observation.Unit, observation.Result);
            }
            case "categorical":
            {
                var allowed = item.AllowedValues ?? [];
                var ok = allowed.Any(a => string.Equals(a, value, StringComparison.OrdinalIgnoreCase));
                var computed = ok ? CriterionStatus.Pass : CriterionStatus.Fail;
                if (observation.Result is "Pass" or "Fail" && observation.Result != computed)
                    return new CriterionEvaluation(key, item.Text, CriterionStatus.Invalid,
                        "The recorded Pass/Fail result contradicts the allowed values.",
                        value, observation.Unit, observation.Result);
                return new CriterionEvaluation(key, item.Text, computed,
                    ok ? null : "Observed value is not an allowed value.", value,
                    observation.Unit, observation.Result);
            }
            case "check":
                if (observation.Result is not ("Pass" or "Fail"))
                    return new CriterionEvaluation(key, item.Text, CriterionStatus.Invalid,
                        "A Pass or Fail result is required.", value, observation.Unit,
                        observation.Result);
                return new CriterionEvaluation(key, item.Text,
                    observation.Result == "Pass" ? CriterionStatus.Pass : CriterionStatus.Fail,
                    observation.Result == "Pass" ? null : "Check failed.", value,
                    observation.Unit, observation.Result);
            default:
                if (string.IsNullOrWhiteSpace(value))
                    return new CriterionEvaluation(key, item.Text, CriterionStatus.Invalid,
                        "An observation is required.", value, observation.Unit, observation.Result);
                return new CriterionEvaluation(key, item.Text,
                    observation.Result == "Fail" ? CriterionStatus.Fail : CriterionStatus.Pass,
                    observation.Result == "Fail" ? "Observation marked Fail." : null,
                    value, observation.Unit, observation.Result);
        }
    }

    private static bool Matches(string observationItem, TemplateItem item) =>
        string.Equals(observationItem, item.Code, StringComparison.OrdinalIgnoreCase)
        || string.Equals(observationItem, item.Text, StringComparison.OrdinalIgnoreCase);
}
