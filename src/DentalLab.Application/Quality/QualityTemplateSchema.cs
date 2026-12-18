// Module 07: safe declarative inspection template schema validation + condition
// evaluation. No JavaScript/eval/SQL: conditions are typed rules evaluated in
// a bounded recursion over submitted values.

using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Quality;

public static class QualityTemplateSchemaValidator
{
    private static readonly Regex CodeRegex = new("^[A-Za-z][A-Za-z0-9_.-]{0,63}$", RegexOptions.Compiled);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.Never
    };

    public static Result<QualityTemplateSchema> ValidateAndNormalize(QualityTemplateSchema? schema)
    {
        var errors = new List<string>();
        if (schema is null) return Result<QualityTemplateSchema>.Fail(Errors.Validation("A template schema is required."));
        if (schema.Sections is null || schema.Sections.Count is < 1 or > 20)
            errors.Add("Provide 1-20 inspection sections.");
        if (schema.Instructions is { Length: > 4000 }) errors.Add("Instructions are limited to 4000 characters.");
        ValidateInspectorRequirements(schema.InspectorRequirements, errors);

        var sections = new List<QualityTemplateSection>();
        var fieldCodes = new Dictionary<string, QualityTemplateField>(StringComparer.OrdinalIgnoreCase);
        var sectionIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var fieldIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var totalFields = 0;
        foreach (var section in schema.Sections ?? [])
        {
            if (section is null) { errors.Add("Sections cannot be null."); continue; }
            var sid = (section.Id ?? string.Empty).Trim();
            if (!CodeRegex.IsMatch(sid)) errors.Add($"Section id '{sid}' is invalid.");
            if (!sectionIds.Add(sid)) errors.Add($"Duplicate section id '{sid}'.");
            var title = (section.Title ?? string.Empty).Trim();
            if (title.Length is < 1 or > 200) errors.Add($"Section '{sid}' title is required (1-200 characters).");
            if (section.Description is { Length: > 1000 }) errors.Add($"Section '{sid}' description is limited to 1000 characters.");
            var fields = new List<QualityTemplateField>();
            var seenOrders = new HashSet<int>();
            foreach (var field in section.Fields ?? [])
            {
                totalFields++;
                if (totalFields > 100) { errors.Add("A template may define at most 100 fields."); break; }
                ValidateField(field, fieldIds, fieldCodes, errors, out var normalized);
                if (normalized is not null)
                {
                    if (normalized.Order is { } order && !seenOrders.Add(order))
                        errors.Add($"Duplicate field order {order} in section '{sid}'.");
                    fields.Add(normalized);
                }
            }
            if (fields.Count == 0) errors.Add($"Section '{sid}' must contain at least one field.");
            sections.Add(new QualityTemplateSection(sid, title, Blank(section.Description), section.Order, fields));
        }
        if (totalFields == 0) errors.Add("A template requires at least one field.");

        // Second pass: validate conditional references after all field types are known.
        foreach (var section in sections)
        {
            foreach (var field in section.Fields)
            {
                if (field.Condition is not null)
                    ValidateConditionGroup(field.Condition, field.Code, fieldCodes, 0, errors, $"Field '{field.Code}'");
            }
        }

        if (errors.Count > 0)
            return Result<QualityTemplateSchema>.Fail(Errors.Validation(string.Join(" ", errors.Distinct())));
        var ordered = sections
            .OrderBy(s => s.Order).ThenBy(s => s.Id, StringComparer.Ordinal)
            .Select(s => s with
            {
                Fields = s.Fields.OrderBy(f => f.Order ?? int.MaxValue).ThenBy(f => f.Code, StringComparer.Ordinal).ToList()
            }).ToList();
        return Result<QualityTemplateSchema>.Ok(schema with { Sections = ordered });
    }

    private static void ValidateInspectorRequirements(QualityInspectorRequirementSpec? req, List<string> errors)
    {
        if (req is null) return;
        if (req.SkillId == Guid.Empty) errors.Add("Inspector requirement skill id cannot be empty.");
        if (req.CertificationTypeId == Guid.Empty) errors.Add("Inspector requirement certification type id cannot be empty.");
        if (req.WorkcenterRequirementId == Guid.Empty) errors.Add("Inspector requirement work center id cannot be empty.");
        if (req.MinLevelOrdinal is < 1 or > 20) errors.Add("Inspector minimum proficiency must be 1-20.");
        if (req.RequiredPermission is { Length: > 100 }) errors.Add("Inspector required permission is limited to 100 characters.");
    }

    private static void ValidateField(
        QualityTemplateField? field, HashSet<string> fieldIds,
        Dictionary<string, QualityTemplateField> fieldCodes, List<string> errors,
        out QualityTemplateField? normalized)
    {
        normalized = null;
        if (field is null) { errors.Add("Fields cannot be null."); return; }
        var id = (field.Id ?? string.Empty).Trim();
        var code = (field.Code ?? string.Empty).Trim();
        var label = (field.Label ?? string.Empty).Trim();
        if (!CodeRegex.IsMatch(id)) errors.Add($"Field id '{id}' is invalid.");
        if (!CodeRegex.IsMatch(code)) errors.Add($"Field code '{code}' is invalid.");
        if (!fieldIds.Add(id)) errors.Add($"Duplicate field id '{id}'.");
        if (!fieldCodes.TryAdd(code, field)) errors.Add($"Duplicate field code '{code}'.");
        if (label.Length is < 1 or > 200) errors.Add($"Field '{code}' label is required (1-200 characters).");
        if (field.Description is { Length: > 1000 }) errors.Add($"Field '{code}' description is limited to 1000 characters.");
        if (field.Instructions is { Length: > 2000 }) errors.Add($"Field '{code}' instructions are limited to 2000 characters.");

        var type = QualityFieldTypes.All.FirstOrDefault(t => string.Equals(t, field.Type, StringComparison.OrdinalIgnoreCase));
        if (type is null)
        {
            errors.Add($"Field '{code}' has unknown type '{field.Type}'.");
            return;
        }
        var criticality = QualityCriticalities.All.FirstOrDefault(c => string.Equals(c, field.Criticality, StringComparison.OrdinalIgnoreCase))
            ?? (field.Criticality is null ? QualityCriticalities.Major : null);
        if (criticality is null) errors.Add($"Field '{code}' criticality must be Critical, Major or Minor.");
        var failureCategory = field.FailureCategory is null ? QualityFailureCategories.Other
            : QualityFailureCategories.All.FirstOrDefault(f => string.Equals(f, field.FailureCategory, StringComparison.OrdinalIgnoreCase));
        if (failureCategory is null) errors.Add($"Field '{code}' has an unknown failure category.");
        var evidenceRule = field.EvidenceRule is null ? QualityEvidenceRules.Never
            : QualityEvidenceRules.All.FirstOrDefault(r => string.Equals(r, field.EvidenceRule, StringComparison.OrdinalIgnoreCase));
        if (evidenceRule is null) errors.Add($"Field '{code}' evidence rule must be Never, Always, OnFailure or OnSelectedResult.");
        var evidenceOn = field.EvidenceOnResults?.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (evidenceRule == QualityEvidenceRules.OnSelectedResult)
        {
            if (evidenceOn is null || evidenceOn.Count == 0) errors.Add($"Field '{code}' requires evidenceOnResults for OnSelectedResult evidence rule.");
            else
            {
                var allowedStatuses = new[] { "Pass", "Fail", "NA", "NotApplicable", "RequiresReview" };
                if (evidenceOn.Any(s => !allowedStatuses.Contains(s, StringComparer.OrdinalIgnoreCase)))
                    errors.Add($"Field '{code}' evidenceOnResults contains an unknown result status.");
            }
        }
        else if (evidenceOn is { Count: > 0 })
            errors.Add($"Field '{code}' evidenceOnResults is only valid with OnSelectedResult.");

        if (field.Precision is < 0 or > 6) errors.Add($"Field '{code}' precision must be 0-6.");
        if (field.Order is < 0 or > 10000) errors.Add($"Field '{code}' order must be 0-10000.");

        var isNumeric = type is QualityFieldTypes.Integer or QualityFieldTypes.Decimal
            or QualityFieldTypes.NumericMeasurement or QualityFieldTypes.Rating;
        var isSelect = type is QualityFieldTypes.SingleSelect or QualityFieldTypes.MultiSelect or QualityFieldTypes.Radio;
        var options = field.Options?.Where(o => !string.IsNullOrWhiteSpace(o)).Select(o => o.Trim()).ToList();
        if (isSelect)
        {
            if (options is null || options.Count is < 1 or > 50) errors.Add($"Field '{code}' requires 1-50 options.");
            else if (options.Distinct(StringComparer.OrdinalIgnoreCase).Count() != options.Count) errors.Add($"Field '{code}' options must be unique.");
            else if (options.Any(o => o.Length > 100)) errors.Add($"Field '{code}' options are limited to 100 characters.");
        }
        else if (options is { Count: > 0 }) errors.Add($"Field '{code}' options are only valid for select/radio fields.");

        var unit = QualityMeasurementUnits.NormalizeCode(field.Unit);
        if (field.Unit is not null && unit is null) errors.Add($"Field '{code}' uses an unknown measurement unit '{field.Unit}'.");
        if (type == QualityFieldTypes.NumericMeasurement)
        {
            if (unit is null) errors.Add($"Field '{code}' NumericMeasurement requires a known unit.");
            if (field.Min is null && field.Max is null && (field.Target is null || field.Tolerance is null))
                errors.Add($"Field '{code}' NumericMeasurement requires min/max or target with tolerance.");
            if (field.InstrumentRequired is { Length: > 200 }) errors.Add($"Field '{code}' instrument requirement is limited to 200 characters.");
            if (field.AllowNa) errors.Add($"Field '{code}' NumericMeasurement cannot allow Not Applicable.");
        }
        else
        {
            if (field.Unit is not null || field.Target is not null || field.Tolerance is not null || field.InstrumentRequired is not null)
                errors.Add($"Field '{code}' unit/target/tolerance/instrument fields are only valid for NumericMeasurement.");
            if (field.Min is not null || field.Max is not null)
            {
                if (!isNumeric) errors.Add($"Field '{code}' min/max are only valid for numeric fields.");
            }
        }
        if (field.Min is { } min && field.Max is { } max && min > max)
            errors.Add($"Field '{code}' min cannot exceed max.");
        if (field.Target is { } target && field.Tolerance is { } tolerance && tolerance < 0)
            errors.Add($"Field '{code}' tolerance cannot be negative.");
        if (type != QualityFieldTypes.NumericMeasurement && (field.MinInclusive is not null || field.MaxInclusive is not null))
            errors.Add($"Field '{code}' inclusive bounds are only valid for NumericMeasurement.");
        if (field.AllowConditional && type == QualityFieldTypes.NumericMeasurement && criticality == QualityCriticalities.Critical)
            errors.Add($"Field '{code}' is Critical and cannot allow conditional acceptance.");
        if (field.EvidenceRule == QualityEvidenceRules.Always && !field.Required)
            errors.Add($"Field '{code}' with Always evidence rule must be required.");

        normalized = field with
        {
            Id = id, Code = code, Label = label, Type = type, Description = Blank(field.Description),
            Instructions = Blank(field.Instructions), Options = isSelect ? options : null, Unit = unit,
            Criticality = criticality, FailureCategory = failureCategory, EvidenceRule = evidenceRule,
            EvidenceOnResults = evidenceOn is { Count: > 0 } ? evidenceOn : null,
            Precision = type == QualityFieldTypes.Integer ? 0 : field.Precision,
            InstrumentRequired = type == QualityFieldTypes.NumericMeasurement ? Blank(field.InstrumentRequired) : null,
        };
    }

    private static void ValidateConditionGroup(
        QualityConditionGroup? group, string ownerField, IReadOnlyDictionary<string, QualityTemplateField> fields,
        int depth, List<string> errors, string context)
    {
        if (group is null) return;
        if (depth > 3) { errors.Add($"{context}: condition nesting is limited to 3 levels."); return; }
        if (!string.Equals(group.Mode, "All", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(group.Mode, "Any", StringComparison.OrdinalIgnoreCase))
            errors.Add($"{context}: condition mode must be All or Any.");
        var ruleCount = group.Rules?.Count ?? 0;
        var groupCount = group.Groups?.Count ?? 0;
        if (ruleCount + groupCount == 0) errors.Add($"{context}: condition group cannot be empty.");
        foreach (var rule in group.Rules ?? [])
        {
            if (rule is null) { errors.Add($"{context}: condition rule cannot be null."); continue; }
            if (!fields.TryGetValue(rule.Field ?? string.Empty, out var target))
            {
                errors.Add($"{context}: condition references unknown field '{rule.Field}'.");
                continue;
            }
            if (string.Equals(target.Code, ownerField, StringComparison.OrdinalIgnoreCase))
                errors.Add($"{context}: condition cannot reference its own field.");
            var op = QualityRuleOperators.All.FirstOrDefault(o => string.Equals(o, rule.Operator, StringComparison.OrdinalIgnoreCase));
            if (op is null) { errors.Add($"{context}: unknown condition operator '{rule.Operator}'."); continue; }
            if (op is QualityRuleOperators.IsEmpty or QualityRuleOperators.IsNotEmpty) continue;
            if (op is QualityRuleOperators.In or QualityRuleOperators.NotIn)
            {
                if (rule.Values is null || rule.Values.Count == 0 || rule.Values.Any(string.IsNullOrWhiteSpace))
                    errors.Add($"{context}: {op} requires a non-empty values list.");
            }
            else if (rule.Value is null)
                errors.Add($"{context}: {op} requires a value.");
        }
        foreach (var nested in group.Groups ?? [])
            ValidateConditionGroup(nested, ownerField, fields, depth + 1, errors, context);
    }

    public static string Serialize(QualityTemplateSchema schema) =>
        JsonSerializer.Serialize(schema, Json);

    public static Result<QualityTemplateSchema> Parse(string schemaJson)
    {
        try
        {
            var schema = JsonSerializer.Deserialize<QualityTemplateSchema>(schemaJson, Json);
            return ValidateAndNormalize(schema);
        }
        catch (JsonException)
        {
            return Result<QualityTemplateSchema>.Fail(Errors.Validation("Stored template schema is not valid JSON."));
        }
    }

    internal static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public static class QualityConditionEvaluator
{
    public static bool IsActive(QualityConditionGroup? condition, IReadOnlyDictionary<string, JsonElement> values)
    {
        if (condition is null) return true;
        return EvaluateGroup(condition, values, 0);
    }

    private static bool EvaluateGroup(QualityConditionGroup group, IReadOnlyDictionary<string, JsonElement> values, int depth)
    {
        if (depth > 3) return false;
        var any = string.Equals(group.Mode, "Any", StringComparison.OrdinalIgnoreCase);
        var results = new List<bool>();
        foreach (var rule in group.Rules ?? [])
            results.Add(EvaluateRule(rule, values));
        foreach (var nested in group.Groups ?? [])
            results.Add(EvaluateGroup(nested, values, depth + 1));
        if (results.Count == 0) return false;
        return any ? results.Any(x => x) : results.All(x => x);
    }

    private static bool EvaluateRule(QualityConditionRule rule, IReadOnlyDictionary<string, JsonElement> values)
    {
        values.TryGetValue(rule.Field, out var raw);
        var op = rule.Operator;
        var isEmpty = IsEmpty(raw);
        if (string.Equals(op, QualityRuleOperators.IsEmpty, StringComparison.OrdinalIgnoreCase)) return isEmpty;
        if (string.Equals(op, QualityRuleOperators.IsNotEmpty, StringComparison.OrdinalIgnoreCase)) return !isEmpty;
        if (isEmpty) return false;

        var candidates = Flatten(raw);
        var ruleValues = rule.Values?.Count > 0 ? rule.Values : (rule.Value is not null ? [rule.Value] : []);
        if (string.Equals(op, QualityRuleOperators.In, StringComparison.OrdinalIgnoreCase))
            return ruleValues.Any(rv => candidates.Any(c => string.Equals(c, rv.Trim(), StringComparison.OrdinalIgnoreCase)));
        if (string.Equals(op, QualityRuleOperators.NotIn, StringComparison.OrdinalIgnoreCase))
            return ruleValues.All(rv => candidates.All(c => !string.Equals(c, rv.Trim(), StringComparison.OrdinalIgnoreCase)));

        if (string.Equals(op, QualityRuleOperators.Equals, StringComparison.OrdinalIgnoreCase))
            return ruleValues.Any(rv => candidates.Any(c => EqualsLoose(c, rv)));
        if (string.Equals(op, QualityRuleOperators.NotEquals, StringComparison.OrdinalIgnoreCase))
            return ruleValues.All(rv => candidates.All(c => !EqualsLoose(c, rv)));

        // Numeric comparisons require numeric operands; invalid comparison is false.
        if (!TryNumber(candidates.FirstOrDefault(), out var left)) return false;
        if (!TryNumber(ruleValues.FirstOrDefault(), out var right)) return false;
        return op switch
        {
            QualityRuleOperators.GreaterThan => left > right,
            QualityRuleOperators.GreaterThanOrEqual => left >= right,
            QualityRuleOperators.LessThan => left < right,
            QualityRuleOperators.LessThanOrEqual => left <= right,
            _ => false
        };
    }

    private static bool IsEmpty(JsonElement raw)
    {
        return raw.ValueKind switch
        {
            JsonValueKind.Undefined or JsonValueKind.Null => true,
            JsonValueKind.String => string.IsNullOrWhiteSpace(raw.GetString()),
            JsonValueKind.Array => raw.GetArrayLength() == 0,
            _ => false
        };
    }

    private static List<string> Flatten(JsonElement raw)
    {
        var result = new List<string>();
        switch (raw.ValueKind)
        {
            case JsonValueKind.String: result.Add(raw.GetString() ?? string.Empty); break;
            case JsonValueKind.Number: result.Add(raw.GetRawText()); break;
            case JsonValueKind.True: result.Add("true"); break;
            case JsonValueKind.False: result.Add("false"); break;
            case JsonValueKind.Array:
                foreach (var item in raw.EnumerateArray())
                    if (item.ValueKind == JsonValueKind.String) result.Add(item.GetString() ?? string.Empty);
                    else if (item.ValueKind is JsonValueKind.Number) result.Add(item.GetRawText());
                break;
        }
        return result;
    }

    private static bool EqualsLoose(string left, string? right)
    {
        if (right is null) return false;
        if (TryNumber(left, out var l) && TryNumber(right, out var r)) return l == r;
        return string.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryNumber(string? value, out decimal number)
    {
        number = 0m;
        if (string.IsNullOrWhiteSpace(value)) return false;
        return QualityMeasurementUnits.TryParseDecimal(value, out number, out _, out _);
    }
}
