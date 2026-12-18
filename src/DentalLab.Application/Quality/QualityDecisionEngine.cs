// Module 07: deterministic server-side Quality Decision Engine. It validates
// typed values, evaluates safe conditions, checks measurement units/ranges
// with exact decimal comparisons (no silent rounding), verifies evidence
// rules and produces an explainable outcome. No eval/SQL/JavaScript.

using System.Globalization;
using System.Text.Json;
using DentalLab.Domain.Quality;

namespace DentalLab.Application.Quality;

public sealed record QualityDecisionFieldResult(
    string FieldCode, string FieldLabel, string FieldType, string Status, bool Active, bool Required,
    string Criticality, string? Message, string? RawValue, decimal? NumericValue,
    string? EnteredUnit, string? NormalizedUnit, decimal? NormalizedValue,
    decimal? Min, decimal? Max, bool MinInclusive, bool MaxInclusive,
    string? FailureCategory, bool AllowConditional, string EvidenceRule,
    int EvidenceCount, bool EvidenceSatisfied, string? EvidenceRuleDetail);

public sealed record QualityDecisionResult(
    string Outcome, string Summary,
    IReadOnlyList<QualityDecisionFieldResult> Fields,
    IReadOnlyList<string> PassedFields, IReadOnlyList<string> FailedFields,
    IReadOnlyList<string> MissingFields, IReadOnlyList<string> InvalidFields,
    IReadOnlyList<string> MissingEvidenceFields, IReadOnlyList<string> Warnings,
    IReadOnlyList<string> AppliedPolicyCodes, bool ReviewRequired,
    bool CanConditionallyAccept, bool HasCriticalFailure);

public static class QualityDecisionEngine
{
    public const string FieldPass = "Pass";
    public const string FieldFail = "Fail";
    public const string FieldMissing = "Missing";
    public const string FieldInvalid = "Invalid";
    public const string FieldSkipped = "Skipped";
    public const string FieldNotApplicable = "NotApplicable";
    public const string FieldRequiresReview = "RequiresReview";

    public static QualityDecisionResult Evaluate(
        QualityTemplateSchema schema, IReadOnlyDictionary<string, JsonElement>? values,
        IReadOnlyDictionary<string, int>? evidenceCounts, bool reviewRequired,
        bool allowConditionalByPlan, bool allowConditionalBySettings, bool allowConditionalByStage = true)
    {
        values ??= new Dictionary<string, JsonElement>();
        evidenceCounts ??= new Dictionary<string, int>();
        var fields = new List<QualityDecisionFieldResult>();
        var passed = new List<string>();
        var failed = new List<string>();
        var missing = new List<string>();
        var invalid = new List<string>();
        var missingEvidence = new List<string>();
        var warnings = new List<string>();
        var policy = new List<string>();
        var incomplete = false;

        foreach (var section in schema.Sections.OrderBy(s => s.Order))
        {
            foreach (var field in section.Fields.OrderBy(f => f.Order ?? int.MaxValue).ThenBy(f => f.Code, StringComparer.Ordinal))
            {
                var active = QualityConditionEvaluator.IsActive(field.Condition, values);
                var criticality = NormalizeCriticality(field.Criticality);
                var evidenceRule = NormalizeEvidenceRule(field.EvidenceRule);
                var evidenceCount = CountEvidence(evidenceCounts, field.Code);
                var evidenceSatisfied = true;
                string? evidenceDetail = null;
                if (!active)
                {
                    fields.Add(new QualityDecisionFieldResult(field.Code, field.Label, field.Type,
                        FieldSkipped, false, field.Required, criticality, "Field condition was not met.",
                        null, null, null, null, null, null, null, true, true,
                        field.FailureCategory ?? QualityFailureCategories.Other, field.AllowConditional,
                        evidenceRule, evidenceCount, true, null));
                    continue;
                }

                var raw = ExtractValue(values, field.Code, out var rawText, out var unitFromObject);
                var result = EvaluateField(field, raw, rawText, unitFromObject, evidenceCount);
                if (field.Required && result.Status == FieldMissing)
                {
                    incomplete = true;
                    missing.Add(field.Code);
                }
                else if (field.Required && result.Status == FieldInvalid)
                {
                    incomplete = true;
                    invalid.Add(field.Code);
                }
                else if (result.Status == FieldRequiresReview)
                {
                    incomplete = true;
                    invalid.Add(field.Code);
                    warnings.Add($"Field '{field.Code}' requires review before it can pass.");
                }

                // Evidence rules (backend authority; conditions never override them).
                var needsEvidence = evidenceRule switch
                {
                    QualityEvidenceRules.Always => true,
                    QualityEvidenceRules.OnFailure => result.Status == FieldFail,
                    QualityEvidenceRules.OnSelectedResult => EvidenceResultSelected(field, result),
                    _ => false
                };
                if (field.Type is QualityFieldTypes.File or QualityFieldTypes.Image && field.Required)
                    needsEvidence = true;
                if (needsEvidence && evidenceCount == 0)
                {
                    evidenceSatisfied = false;
                    evidenceDetail = $"Evidence is required for field '{field.Code}' ({evidenceRule}).";
                    incomplete = true;
                    missingEvidence.Add(field.Code);
                }

                var finalStatus = result.Status;
                string? message = result.Message;
                if (!evidenceSatisfied && finalStatus != FieldFail)
                {
                    finalStatus = FieldInvalid;
                    message = evidenceDetail;
                }
                if (!evidenceSatisfied && finalStatus == FieldFail)
                    warnings.Add(evidenceDetail!);

                fields.Add(new QualityDecisionFieldResult(
                    field.Code, field.Label, field.Type, finalStatus, true, field.Required, criticality,
                    message, result.RawValue, result.NumericValue, result.EnteredUnit, result.NormalizedUnit,
                    result.NormalizedValue, result.Min, result.Max, result.MinInclusive, result.MaxInclusive,
                    field.FailureCategory ?? QualityFailureCategories.Other, field.AllowConditional && field.Type != QualityFieldTypes.NumericMeasurement
                        ? field.AllowConditional : field.AllowConditional,
                    evidenceRule, evidenceCount, evidenceSatisfied, evidenceDetail));

                if (finalStatus == FieldPass) passed.Add(field.Code);
                else if (finalStatus == FieldFail)
                {
                    if (field.Required || criticality == QualityCriticalities.Critical)
                        failed.Add(field.Code);
                    else
                        warnings.Add($"Optional criterion '{field.Code}' failed: {message ?? "failed"}");
                }
                else if (finalStatus == FieldNotApplicable)
                {
                    warnings.Add($"Field '{field.Code}' recorded as Not Applicable.");
                }
                else if (finalStatus == FieldSkipped && field.Required)
                {
                    // Should only happen when not active; active fields always evaluate above.
                }
            }
        }

        var activeCount = fields.Count(f => f.Active);
        var hasCriticalFailure = fields.Any(f => f.Status == FieldFail && f.Criticality == QualityCriticalities.Critical);
        var hasBlockingFailure = failed.Count > 0;
        bool canConditional = allowConditionalByPlan && allowConditionalBySettings && allowConditionalByStage
            && hasBlockingFailure && !hasCriticalFailure && !incomplete
            && fields.Where(f => f.Status == FieldFail).All(f => f.AllowConditional && f.FieldType != QualityFieldTypes.NumericMeasurement || f.AllowConditional);
        if (allowConditionalByPlan && allowConditionalBySettings && allowConditionalByStage && hasBlockingFailure && !hasCriticalFailure && !incomplete)
            policy.Add("conditional-acceptance-eligible");
        if (reviewRequired)
            policy.Add("independent-review-required");
        policy.Add("measurement-units-dimension-checked");
        policy.Add("no-silent-rounding");

        string outcome;
        string summary;
        if (incomplete)
        {
            outcome = QualityInspectionDecisions.Incomplete;
            summary = "Inspection is incomplete: required results, valid measurements or required evidence are missing.";
        }
        else if (hasBlockingFailure)
        {
            outcome = QualityInspectionDecisions.Fail;
            summary = hasCriticalFailure
                ? "Inspection failed because one or more critical criteria failed."
                : "Inspection failed because one or more required criteria failed.";
        }
        else if (activeCount == 0)
        {
            outcome = QualityInspectionDecisions.NotApplicable;
            summary = "No inspection criteria were active for the recorded values.";
        }
        else if (reviewRequired)
        {
            outcome = QualityInspectionDecisions.RequiresReview;
            summary = "All mandatory criteria passed; independent review is required before approval.";
        }
        else
        {
            outcome = QualityInspectionDecisions.Pass;
            summary = "All mandatory criteria passed.";
        }

        return new QualityDecisionResult(outcome, summary, fields, passed, failed, missing, invalid,
            missingEvidence, warnings, policy, reviewRequired, canConditional, hasCriticalFailure);
    }

    private static string NormalizeCriticality(string? value) =>
        QualityCriticalities.All.FirstOrDefault(c => string.Equals(c, value, StringComparison.OrdinalIgnoreCase))
        ?? QualityCriticalities.Major;

    private static string NormalizeEvidenceRule(string? value) =>
        QualityEvidenceRules.All.FirstOrDefault(r => string.Equals(r, value, StringComparison.OrdinalIgnoreCase))
        ?? QualityEvidenceRules.Never;

    private static int CountEvidence(IReadOnlyDictionary<string, int> counts, string fieldCode) =>
        counts.TryGetValue(fieldCode, out var count) ? count : 0;

    private static bool EvidenceResultSelected(QualityTemplateField field, FieldOutcome result)
    {
        var statuses = field.EvidenceOnResults ?? [];
        if (statuses.Count == 0) return false;
        var code = result.Status switch
        {
            FieldPass => "Pass",
            FieldFail => "Fail",
            FieldNotApplicable => "NA",
            FieldRequiresReview => "RequiresReview",
            _ => result.Status
        };
        return statuses.Any(s => string.Equals(s, code, StringComparison.OrdinalIgnoreCase)
            || (string.Equals(s, "NotApplicable", StringComparison.OrdinalIgnoreCase) && code == "NA"));
    }

    private static FieldOutcome EvaluateField(
        QualityTemplateField field, JsonElement? raw, string? rawText, string? unitFromObject, int evidenceCount)
    {
        var type = field.Type;
        var minInclusive = field.MinInclusive ?? true;
        var maxInclusive = field.MaxInclusive ?? true;
        if (type is QualityFieldTypes.File or QualityFieldTypes.Image)
        {
            if (evidenceCount > 0)
                return new FieldOutcome(FieldPass, null, rawText ?? "evidence");
            return new FieldOutcome(field.Required ? FieldMissing : FieldSkipped,
                field.Required ? "Evidence file is required." : null);
        }
        var empty = IsEmpty(raw);
        if (empty)
        {
            if (field.Required) return new FieldOutcome(FieldMissing, "A required value is missing.");
            return new FieldOutcome(FieldSkipped, null);
        }
        switch (type)
        {
            case QualityFieldTypes.ShortText:
            case QualityFieldTypes.LongText:
            {
                var text = rawText?.Trim() ?? string.Empty;
                if (text.Length == 0) return new FieldOutcome(FieldMissing, "Text value is required.");
                if (type == QualityFieldTypes.ShortText && text.Length > 500)
                    return new FieldOutcome(FieldInvalid, "Short text is limited to 500 characters.");
                if (type == QualityFieldTypes.LongText && text.Length > 4000)
                    return new FieldOutcome(FieldInvalid, "Long text is limited to 4000 characters.");
                return new FieldOutcome(FieldPass, null, text);
            }
            case QualityFieldTypes.Boolean:
            case QualityFieldTypes.Checkbox:
            {
                if (TryBool(raw, out var b)) return new FieldOutcome(FieldPass, null, b ? "true" : "false");
                return new FieldOutcome(FieldInvalid, "A boolean value is required.");
            }
            case QualityFieldTypes.SingleSelect:
            case QualityFieldTypes.Radio:
            {
                var text = rawText?.Trim() ?? string.Empty;
                var option = field.Options?.FirstOrDefault(o => string.Equals(o, text, StringComparison.OrdinalIgnoreCase));
                if (option is null) return new FieldOutcome(FieldInvalid, "Value is not an allowed option.", text);
                return new FieldOutcome(FieldPass, null, option);
            }
            case QualityFieldTypes.MultiSelect:
            {
                var values = ExtractStringArray(raw);
                if (values is null || values.Count == 0)
                    return new FieldOutcome(field.Required ? FieldMissing : FieldSkipped, "Select at least one option.");
                var allowed = field.Options ?? [];
                var canonical = new List<string>();
                foreach (var v in values)
                {
                    var option = allowed.FirstOrDefault(o => string.Equals(o, v.Trim(), StringComparison.OrdinalIgnoreCase));
                    if (option is null)
                        return new FieldOutcome(FieldInvalid, $"Value '{v}' is not an allowed option.", rawText);
                    canonical.Add(option);
                }
                return new FieldOutcome(FieldPass, null, string.Join(", ", canonical));
            }
            case QualityFieldTypes.Date:
            {
                if (DateOnly.TryParseExact(rawText?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out var date))
                    return new FieldOutcome(FieldPass, null, date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                return new FieldOutcome(FieldInvalid, "Date must be yyyy-MM-dd.", rawText);
            }
            case QualityFieldTypes.Time:
            {
                if (TimeOnly.TryParseExact(rawText?.Trim(), "HH:mm", CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out var time))
                    return new FieldOutcome(FieldPass, null, time.ToString("HH:mm", CultureInfo.InvariantCulture));
                return new FieldOutcome(FieldInvalid, "Time must be HH:mm.", rawText);
            }
            case QualityFieldTypes.DateTime:
            {
                if (DateTimeOffset.TryParse(rawText, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dt))
                    return new FieldOutcome(FieldPass, null, dt.ToString("O", CultureInfo.InvariantCulture));
                return new FieldOutcome(FieldInvalid, "Date/time must be an ISO timestamp.", rawText);
            }
            case QualityFieldTypes.PassFail:
            case QualityFieldTypes.PassFailNA:
            {
                var text = rawText?.Trim() ?? string.Empty;
                if (string.Equals(text, "Pass", StringComparison.OrdinalIgnoreCase))
                    return new FieldOutcome(FieldPass, null, "Pass");
                if (string.Equals(text, "Fail", StringComparison.OrdinalIgnoreCase))
                    return new FieldOutcome(FieldFail, "Recorded result is Fail.", "Fail");
                if (string.Equals(text, "NotInspected", StringComparison.OrdinalIgnoreCase))
                    return new FieldOutcome(FieldMissing, "Criterion was not inspected.");
                if (string.Equals(text, "RequiresReview", StringComparison.OrdinalIgnoreCase))
                    return new FieldOutcome(FieldRequiresReview, "Criterion was marked as requiring review.", "RequiresReview");
                if (type == QualityFieldTypes.PassFailNA
                    && (string.Equals(text, "NA", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(text, "NotApplicable", StringComparison.OrdinalIgnoreCase)))
                {
                    if (field.AllowNa) return new FieldOutcome(FieldNotApplicable, null, "Not Applicable");
                    return new FieldOutcome(FieldInvalid, "Not Applicable is not allowed for this criterion.");
                }
                return new FieldOutcome(FieldInvalid, "Result must be Pass or Fail.", text);
            }
            case QualityFieldTypes.Integer:
            case QualityFieldTypes.Decimal:
            case QualityFieldTypes.Rating:
            {
                if (!QualityMeasurementUnits.TryParseDecimal(rawText, out var number, out _, out var parseError))
                    return new FieldOutcome(FieldInvalid, parseError, rawText);
                if (type == QualityFieldTypes.Integer && number != decimal.Truncate(number))
                    return new FieldOutcome(FieldInvalid, "An integer value is required.", rawText);
                if (field.Precision is { } precision && QualityMeasurementUnits.DecimalPlaces(rawText) > precision)
                    return new FieldOutcome(FieldInvalid, $"Value exceeds allowed precision ({precision} decimal places).", rawText);
                if (field.Min.HasValue)
                {
                    var min = field.Min.Value;
                    var below = minInclusive ? number < min : number <= min;
                    if (below) return new FieldOutcome(FieldFail,
                        $"Below minimum {min.ToString(CultureInfo.InvariantCulture)}.", rawText, number, Min: min, Max: field.Max, MinInclusive: minInclusive, MaxInclusive: maxInclusive);
                }
                if (field.Max.HasValue)
                {
                    var max = field.Max.Value;
                    var above = maxInclusive ? number > max : number >= max;
                    if (above) return new FieldOutcome(FieldFail,
                        $"Above maximum {max.ToString(CultureInfo.InvariantCulture)}.", rawText, number, Min: field.Min, Max: max, MinInclusive: minInclusive, MaxInclusive: maxInclusive);
                }
                return new FieldOutcome(FieldPass, null, rawText, number, Min: field.Min, Max: field.Max,
                    MinInclusive: minInclusive, MaxInclusive: maxInclusive);
            }
            case QualityFieldTypes.NumericMeasurement:
            {
                var specUnit = QualityMeasurementUnits.Find(field.Unit);
                if (specUnit is null)
                    return new FieldOutcome(FieldInvalid, "Measurement specification has no valid unit.", rawText);
                var enteredUnitRaw = unitFromObject ?? field.Unit;
                var enteredUnit = QualityMeasurementUnits.NormalizeCode(enteredUnitRaw);
                if (enteredUnit is null)
                    return new FieldOutcome(FieldInvalid, "A known measurement unit is required.", rawText, EnteredUnit: enteredUnitRaw);
                if (!QualityMeasurementUnits.TryParseDecimal(rawText, out var measured, out _, out var parseError))
                    return new FieldOutcome(FieldInvalid, parseError, rawText);
                if (field.Precision is { } precision && QualityMeasurementUnits.DecimalPlaces(rawText) > precision)
                    return new FieldOutcome(FieldInvalid, $"Measurement exceeds allowed precision ({precision} decimal places).", rawText);
                if (!QualityMeasurementUnits.TryConvert(measured, enteredUnit, specUnit.Code, out var normalized, out var convError))
                    return new FieldOutcome(FieldInvalid, convError, rawText, measured, enteredUnit);
                var effectiveMin = field.Min;
                var effectiveMax = field.Max;
                if (!effectiveMin.HasValue && field.Target.HasValue && field.Tolerance.HasValue)
                    effectiveMin = field.Target.Value - field.Tolerance.Value;
                if (!effectiveMax.HasValue && field.Target.HasValue && field.Tolerance.HasValue)
                    effectiveMax = field.Target.Value + field.Tolerance.Value;
                var belowMin = effectiveMin.HasValue && (minInclusive ? normalized < effectiveMin.Value : normalized <= effectiveMin.Value);
                var aboveMax = effectiveMax.HasValue && (maxInclusive ? normalized > effectiveMax.Value : normalized >= effectiveMax.Value);
                if (belowMin)
                    return new FieldOutcome(FieldFail,
                        $"Measurement {normalized.ToString(CultureInfo.InvariantCulture)} {specUnit.Code} is below minimum {effectiveMin!.Value.ToString(CultureInfo.InvariantCulture)} {specUnit.Code}.",
                        rawText, measured, enteredUnit, specUnit.Code, normalized, effectiveMin, effectiveMax, minInclusive, maxInclusive);
                if (aboveMax)
                    return new FieldOutcome(FieldFail,
                        $"Measurement {normalized.ToString(CultureInfo.InvariantCulture)} {specUnit.Code} is above maximum {effectiveMax!.Value.ToString(CultureInfo.InvariantCulture)} {specUnit.Code}.",
                        rawText, measured, enteredUnit, specUnit.Code, normalized, effectiveMin, effectiveMax, minInclusive, maxInclusive);
                return new FieldOutcome(FieldPass, null, rawText, measured, enteredUnit, specUnit.Code, normalized,
                    effectiveMin, effectiveMax, minInclusive, maxInclusive);
            }
            default:
                return new FieldOutcome(FieldInvalid, $"Unsupported field type '{type}'.");
        }
    }

    private static JsonElement? ExtractValue(IReadOnlyDictionary<string, JsonElement> values, string fieldCode, out string? rawText, out string? unitFromObject)
    {
        rawText = null;
        unitFromObject = null;
        if (!values.TryGetValue(fieldCode, out var raw)) return null;
        if (raw.ValueKind == JsonValueKind.Object)
        {
            if (raw.TryGetProperty("value", out var v))
            {
                rawText = ElementToText(v);
                if (raw.TryGetProperty("unit", out var u) && u.ValueKind == JsonValueKind.String)
                    unitFromObject = u.GetString();
                return v;
            }
        }
        rawText = ElementToText(raw);
        return raw;
    }

    private static string? ElementToText(JsonElement raw) => raw.ValueKind switch
    {
        JsonValueKind.String => raw.GetString(),
        JsonValueKind.Number => raw.GetRawText(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        JsonValueKind.Array => string.Join(",", raw.EnumerateArray().Select(ElementToText).Where(x => x is not null)),
        _ => raw.GetRawText()
    };

    private static bool IsEmpty(JsonElement? raw)
    {
        if (raw is null || raw.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return true;
        return raw.Value.ValueKind switch
        {
            JsonValueKind.String => string.IsNullOrWhiteSpace(raw.Value.GetString()),
            JsonValueKind.Array => raw.Value.GetArrayLength() == 0,
            _ => false
        };
    }

    private static bool TryBool(JsonElement? raw, out bool value)
    {
        value = false;
        if (raw is null) return false;
        if (raw.Value.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            value = raw.Value.GetBoolean();
            return true;
        }
        if (raw.Value.ValueKind == JsonValueKind.String && bool.TryParse(raw.Value.GetString(), out var parsed))
        {
            value = parsed;
            return true;
        }
        return false;
    }

    private static List<string>? ExtractStringArray(JsonElement? raw)
    {
        if (raw is null) return null;
        if (raw.Value.ValueKind == JsonValueKind.Array)
            return raw.Value.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String)
                .Select(e => e.GetString() ?? string.Empty).Where(s => s.Trim().Length > 0).ToList();
        if (raw.Value.ValueKind == JsonValueKind.Object && raw.Value.TryGetProperty("value", out var v))
            return ExtractStringArray(v);
        if (raw.Value.ValueKind == JsonValueKind.String)
            return raw.Value.GetString()!.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        return null;
    }

    private sealed record FieldOutcome(
        string Status, string? Message, string? RawValue = null, decimal? NumericValue = null,
        string? EnteredUnit = null, string? NormalizedUnit = null, decimal? NormalizedValue = null,
        decimal? Min = null, decimal? Max = null, bool MinInclusive = true, bool MaxInclusive = true);
}
