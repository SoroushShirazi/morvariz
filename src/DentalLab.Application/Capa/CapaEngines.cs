// Module 08: pure, deterministic evaluators for risk models and effectiveness
// verification. No invented scores: numeric models only multiply configured
// scale ordinals against configured thresholds and document every input.

using DentalLab.Domain.Capa;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Capa;

public sealed record CapaRiskEvaluationResult(
    bool Valid, string? ErrorMessage, decimal? Score, string Category, string Explanation);

public sealed record CapaEffectivenessEvaluationRowResult(
    string CriterionCode, string Metric, bool? Met, decimal? ActualValue, decimal? TargetValue,
    int? SampleSize, int? MinimumSampleSize, string Explanation);

public sealed record CapaEffectivenessEvaluation(
    bool Valid, string? ErrorMessage, string Result, string Explanation,
    IReadOnlyList<CapaEffectivenessEvaluationRowResult> Rows);

public static class CapaRiskEngine
{
    public static Result<string> ValidateConfiguration(string method, CapaRiskModelConfigurationView config)
    {
        if (!CapaRiskMethods.All.Contains(method, StringComparer.Ordinal))
            return Result<string>.Fail(Errors.Validation("Unknown risk model method."));
        if (config.Dimensions is null || config.Dimensions.Count is < 1 or > 6)
            return Result<string>.Fail(Errors.Validation("A risk model requires 1-6 dimensions."));
        if (method == CapaRiskMethods.RiskMatrix && config.Dimensions.Count != 2)
            return Result<string>.Fail(Errors.Validation("RiskMatrix requires exactly two dimensions (e.g. severity and likelihood)."));
        if (method == CapaRiskMethods.ThreeFactor && config.Dimensions.Count != 3)
            return Result<string>.Fail(Errors.Validation("ThreeFactor requires exactly three dimensions (e.g. severity, occurrence and detectability)."));
        if (method == CapaRiskMethods.Qualitative && config.Dimensions.Count != 1)
            return Result<string>.Fail(Errors.Validation("Qualitative requires exactly one classification dimension."));

        var dimensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var dim in config.Dimensions)
        {
            if (string.IsNullOrWhiteSpace(dim.Code) || dim.Code.Trim().Length > 40)
                return Result<string>.Fail(Errors.Validation("Each risk dimension requires a code (1-40 characters)."));
            if (!dimensions.Add(dim.Code.Trim()))
                return Result<string>.Fail(Errors.Validation($"Duplicate risk dimension '{dim.Code}'."));
            if (string.IsNullOrWhiteSpace(dim.Label) || dim.Label.Trim().Length > 120)
                return Result<string>.Fail(Errors.Validation($"Dimension '{dim.Code}' requires a label (1-120 characters)."));
            if (dim.Scale is null || dim.Scale.Count is < 2 or > 10)
                return Result<string>.Fail(Errors.Validation($"Dimension '{dim.Code}' requires 2-10 scale options."));
            var optionCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var ordinals = new HashSet<int>();
            foreach (var option in dim.Scale)
            {
                if (string.IsNullOrWhiteSpace(option.Code) || option.Code.Trim().Length > 40)
                    return Result<string>.Fail(Errors.Validation($"Dimension '{dim.Code}' scale options require codes."));
                if (!optionCodes.Add(option.Code.Trim()))
                    return Result<string>.Fail(Errors.Validation($"Duplicate scale option '{option.Code}' in dimension '{dim.Code}'."));
                if (option.Ordinal <= 0) return Result<string>.Fail(Errors.Validation("Scale ordinals must be positive integers."));
                if (!ordinals.Add(option.Ordinal)) return Result<string>.Fail(Errors.Validation("Scale ordinals must be unique within a dimension."));
                if (string.IsNullOrWhiteSpace(option.Label) || option.Label.Trim().Length > 120)
                    return Result<string>.Fail(Errors.Validation("Scale options require labels."));
                if (method == CapaRiskMethods.Qualitative
                    && !CapaRiskCategories.All.Contains(option.Code.Trim(), StringComparer.OrdinalIgnoreCase))
                    return Result<string>.Fail(Errors.Validation(
                        "Qualitative scale option codes must be Low, Moderate, High or Critical."));
            }
        }

        if (method == CapaRiskMethods.Qualitative)
            return Result<string>.Ok("Qualitative configuration requires no numeric calculation.");

        if (config.Thresholds is null || config.Thresholds.Count is < 1 or > 20)
            return Result<string>.Fail(Errors.Validation("Numeric risk models require configured category thresholds."));
        var sorted = config.Thresholds.OrderBy(t => t.MinScore).ToList();
        decimal? previousMax = null;
        foreach (var t in sorted)
        {
            if (!CapaRiskCategories.All.Contains(t.Category, StringComparer.Ordinal))
                return Result<string>.Fail(Errors.Validation("Threshold category must be Low, Moderate, High or Critical."));
            if (t.MinScore > t.MaxScore)
                return Result<string>.Fail(Errors.Validation("Threshold minimum cannot exceed its maximum."));
            if (previousMax.HasValue && t.MinScore <= previousMax.Value)
                return Result<string>.Fail(Errors.Validation("Risk thresholds must not overlap."));
            previousMax = t.MaxScore;
        }
        return Result<string>.Ok("Numeric risk thresholds are non-overlapping.");
    }

    public static CapaRiskEvaluationResult Evaluate(
        string method, CapaRiskModelConfigurationView config, IReadOnlyDictionary<string, string> inputs)
    {
        var validation = ValidateConfiguration(method, config);
        if (validation.IsFailure)
            return new CapaRiskEvaluationResult(false, validation.Error.Message, null, string.Empty, string.Empty);
        if (inputs is null || inputs.Count == 0)
            return new CapaRiskEvaluationResult(false, "Risk inputs are required.", null, string.Empty, string.Empty);

        var normalized = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in inputs)
        {
            if (string.IsNullOrWhiteSpace(kv.Key) || string.IsNullOrWhiteSpace(kv.Value))
                return new CapaRiskEvaluationResult(false, "Each risk input requires a dimension and option.", null, string.Empty, string.Empty);
            normalized[kv.Key.Trim()] = kv.Value.Trim();
        }
        foreach (var dim in config.Dimensions)
        {
            if (!normalized.TryGetValue(dim.Code, out var selected))
                return new CapaRiskEvaluationResult(false, $"Missing input for risk dimension '{dim.Code}'.", null, string.Empty, string.Empty);
            if (!dim.Scale.Any(o => string.Equals(o.Code, selected, StringComparison.OrdinalIgnoreCase)))
                return new CapaRiskEvaluationResult(false, $"Invalid option '{selected}' for risk dimension '{dim.Code}'.", null, string.Empty, string.Empty);
        }
        if (normalized.Keys.Any(k => !config.Dimensions.Any(d => string.Equals(d.Code, k, StringComparison.OrdinalIgnoreCase))))
            return new CapaRiskEvaluationResult(false, "Risk input references an unknown dimension.", null, string.Empty, string.Empty);

        if (method == CapaRiskMethods.Qualitative)
        {
            var dim = config.Dimensions[0];
            var selected = normalized[dim.Code];
            var option = dim.Scale.First(o => string.Equals(o.Code, selected, StringComparison.OrdinalIgnoreCase));
            var category = CapaRiskCategories.All.First(c => string.Equals(c, option.Code, StringComparison.OrdinalIgnoreCase));
            return new CapaRiskEvaluationResult(true, null, null, category,
                $"Qualitative classification: {dim.Label} = {option.Label} ({category}); no numeric score is calculated.");
        }

        decimal score = 1m;
        var parts = new List<string>();
        foreach (var dim in config.Dimensions)
        {
            var option = dim.Scale.First(o => string.Equals(o.Code, normalized[dim.Code], StringComparison.OrdinalIgnoreCase));
            score *= option.Ordinal;
            parts.Add($"{dim.Code}={option.Code}({option.Ordinal})");
        }
        var threshold = config.Thresholds.FirstOrDefault(t => score >= t.MinScore && score <= t.MaxScore);
        if (threshold is null)
            return new CapaRiskEvaluationResult(false,
                $"No configured threshold covers calculated score {score}.", score, string.Empty, string.Empty);
        return new CapaRiskEvaluationResult(true, null, score, threshold.Category,
            $"{method}: {string.Join(" × ", parts)} = {score} → {threshold.Category} " +
            $"(configured threshold {threshold.MinScore}-{threshold.MaxScore}; model v{config.Dimensions.Count}-dimension configured scale).");
    }
}

public static class CapaEffectivenessEngine
{
    public static readonly string[] Comparisons =
        ["GreaterThanOrEqual", "LessThanOrEqual", "GreaterThan", "LessThan", "Equals"];

    public static bool TryCompare(decimal actual, string comparison, decimal target)
    {
        return comparison switch
        {
            "GreaterThanOrEqual" => actual >= target,
            "LessThanOrEqual" => actual <= target,
            "GreaterThan" => actual > target,
            "LessThan" => actual < target,
            "Equals" => actual == target,
            _ => false
        };
    }

    public static CapaEffectivenessEvaluation Evaluate(
        IReadOnlyList<CapaCriterionView> criteria, DateOnly observationStart, DateOnly observationEnd,
        string? requiredDataSources, IReadOnlyList<CapaMeasurementInput> measurements, int? checkSampleSize,
        bool hasEvidence, bool requiredEvidence, DateOnly checkPeriodStart, DateOnly checkPeriodEnd)
    {
        if (checkPeriodStart > checkPeriodEnd)
            return new CapaEffectivenessEvaluation(false, "Check period start cannot be after period end.", string.Empty, string.Empty, []);
        if (criteria.Count == 0)
            return new CapaEffectivenessEvaluation(true, null, CapaEffectivenessResults.RequiresAdditionalReview,
                "No measurable effectiveness criteria are defined; review requires additional criteria.", []);

        var rows = new List<CapaEffectivenessEvaluationRowResult>();
        var byCode = criteria.ToDictionary(c => c.Code, StringComparer.OrdinalIgnoreCase);
        var measurementsByCode = new Dictionary<string, CapaMeasurementInput>(StringComparer.OrdinalIgnoreCase);
        foreach (var m in measurements)
        {
            if (!byCode.ContainsKey(m.CriterionCode))
                return new CapaEffectivenessEvaluation(false, $"Measurement references unknown criterion '{m.CriterionCode}'.", string.Empty, string.Empty, []);
            if (!measurementsByCode.TryAdd(m.CriterionCode, m))
                return new CapaEffectivenessEvaluation(false, $"Duplicate measurement for criterion '{m.CriterionCode}'.", string.Empty, string.Empty, []);
        }

        var missing = 0;
        var insufficient = 0;
        var metTrue = 0;
        var metFalse = 0;
        foreach (var criterion in criteria)
        {
            measurementsByCode.TryGetValue(criterion.Code, out var m);
            var sample = m?.SampleSize ?? checkSampleSize;
            var actual = m?.ActualValue;
            if (actual is null)
            {
                missing++;
                rows.Add(new CapaEffectivenessEvaluationRowResult(criterion.Code, criterion.Metric, null, null,
                    criterion.TargetValue, sample, criterion.MinimumSampleSize, "Actual measurement was not supplied."));
                continue;
            }
            if (criterion.MinimumSampleSize is { } min && (sample ?? 0) < min)
            {
                insufficient++;
                rows.Add(new CapaEffectivenessEvaluationRowResult(criterion.Code, criterion.Metric, null, actual,
                    criterion.TargetValue, sample, min,
                    $"Sample size {sample ?? 0} is below the required minimum {min}."));
                continue;
            }
            if (criterion.TargetValue is null)
            {
                insufficient++;
                rows.Add(new CapaEffectivenessEvaluationRowResult(criterion.Code, criterion.Metric, null, actual,
                    null, sample, criterion.MinimumSampleSize, "Criterion has no target value."));
                continue;
            }
            var met = TryCompare(actual.Value, criterion.Comparison, criterion.TargetValue.Value);
            if (met) metTrue++; else metFalse++;
            rows.Add(new CapaEffectivenessEvaluationRowResult(criterion.Code, criterion.Metric, met, actual,
                criterion.TargetValue, sample, criterion.MinimumSampleSize,
                $"{criterion.Metric}: actual {actual.Value} {(met ? "meets" : "fails")} target {criterion.Comparison} {criterion.TargetValue.Value}" +
                (m?.DataSource is { Length: > 0 } ds ? $" (source: {ds})" : "")));
        }

        if (requiredEvidence && !hasEvidence)
            return new CapaEffectivenessEvaluation(true, null, CapaEffectivenessResults.InsufficientEvidence,
                "Required effectiveness evidence was not supplied.", rows);
        if (checkPeriodEnd < observationEnd)
            return new CapaEffectivenessEvaluation(true, null, CapaEffectivenessResults.MonitoringIncomplete,
                $"Observation period ends {observationEnd:yyyy-MM-dd}; check period ends {checkPeriodEnd:yyyy-MM-dd}.", rows);
        if (missing > 0 || insufficient > 0)
            return new CapaEffectivenessEvaluation(true, null, CapaEffectivenessResults.InsufficientEvidence,
                $"{missing} criterion measurement(s) missing; {insufficient} criterion/criteria with insufficient sample or target.", rows);
        if (metFalse == 0 && metTrue == criteria.Count)
            return new CapaEffectivenessEvaluation(true, null, CapaEffectivenessResults.Effective,
                $"All {criteria.Count} configured criteria met within observation period ending {observationEnd:yyyy-MM-dd}.", rows);
        if (metTrue > 0 && metFalse > 0)
            return new CapaEffectivenessEvaluation(true, null, CapaEffectivenessResults.PartiallyEffective,
                $"{metTrue} of {criteria.Count} criteria met; {metFalse} did not meet the configured target.", rows);
        return new CapaEffectivenessEvaluation(true, null, CapaEffectivenessResults.NotEffective,
            $"No configured criterion met its target ({metFalse} failed).", rows);
    }
}
