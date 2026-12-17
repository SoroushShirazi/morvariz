// Module 03: safe declarative condition evaluator and effective-value
// resolution. No JavaScript, regex, SQL, or dynamic code execution.

using System.Globalization;
using System.Text.Json;

namespace DentalLab.Application.Prescriptions;

public static class PrescriptionConditionEvaluator
{
    public static IReadOnlyDictionary<string, PrescriptionFieldSchema> FieldMap(PrescriptionTemplateSchema schema) =>
        schema.Sections.SelectMany(s => s.Fields)
            .GroupBy(f => f.Key, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

    public static List<string> Dependencies(PrescriptionCondition? condition)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        void Walk(PrescriptionCondition? node)
        {
            if (node is null) return;
            if (node.IsGroup)
            {
                foreach (var child in node.Children ?? []) Walk(child);
                return;
            }
            if (!string.IsNullOrWhiteSpace(node.Field)) result.Add(node.Field);
        }
        Walk(condition);
        return result.OrderBy(x => x, StringComparer.Ordinal).ToList();
    }

    /// <summary>Topological field order for visibility/required evaluation.
    /// Returns null when a cycle exists.</summary>
    public static List<PrescriptionFieldSchema>? TopologicalFields(PrescriptionTemplateSchema schema)
    {
        var fields = schema.Sections.SelectMany(s => s.Fields).ToList();
        var byKey = fields.GroupBy(f => f.Key, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var state = new Dictionary<string, int>(StringComparer.Ordinal);
        var order = new List<PrescriptionFieldSchema>();
        bool Visit(string key)
        {
            if (state.TryGetValue(key, out var s))
            {
                if (s == 1) return false; // cycle
                if (s == 2) return true;
                return true;
            }
            state[key] = 1;
            if (!byKey.TryGetValue(key, out var field)) { state[key] = 2; return true; }
            foreach (var dep in Dependencies(field.Visibility).Concat(Dependencies(field.RequiredWhen)).Distinct())
            {
                if (dep == key) return false;
                if (!Visit(dep)) return false;
            }
            state[key] = 2;
            order.Add(field);
            return true;
        }
        foreach (var field in fields)
            if (!Visit(field.Key)) return null;
        return order;
    }

    public static Dictionary<string, JsonElement> EffectiveValues(
        PrescriptionTemplateSchema schema,
        IReadOnlyDictionary<string, JsonElement> rawValues)
    {
        var fields = FieldMap(schema);
        var effective = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        var ordered = TopologicalFields(schema) ?? schema.Sections.SelectMany(s => s.Fields).ToList();
        foreach (var field in ordered)
        {
            if (!rawValues.TryGetValue(field.Key, out var raw)) continue;
            if (raw.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null) continue;
            if (field.Visibility is not null && !Evaluate(field.Visibility, effective, fields)) continue;
            effective[field.Key] = raw;
        }
        return effective;
    }

    public static bool IsRequired(
        PrescriptionFieldSchema field,
        IReadOnlyDictionary<string, JsonElement> effectiveValues,
        IReadOnlyDictionary<string, PrescriptionFieldSchema> fields)
    {
        if (field.Required) return true;
        return field.RequiredWhen is not null && Evaluate(field.RequiredWhen, effectiveValues, fields);
    }

    public static bool Evaluate(
        PrescriptionCondition? condition,
        IReadOnlyDictionary<string, JsonElement> values,
        IReadOnlyDictionary<string, PrescriptionFieldSchema> fields)
    {
        if (condition is null) return true;
        if (condition.IsGroup)
        {
            var children = condition.Children ?? [];
            if (children.Count == 0) return false;
            return string.Equals(condition.Combinator, "or", StringComparison.OrdinalIgnoreCase)
                ? children.Any(c => Evaluate(c, values, fields))
                : children.All(c => Evaluate(c, values, fields));
        }
        if (string.IsNullOrWhiteSpace(condition.Field) || string.IsNullOrWhiteSpace(condition.Operator))
            return false;
        values.TryGetValue(condition.Field, out var actual);
        if (actual.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null) actual = default;
        var hasActual = actual.ValueKind != JsonValueKind.Undefined && actual.ValueKind != JsonValueKind.Null;
        fields.TryGetValue(condition.Field, out var field);
        var type = field?.Type ?? PrescriptionFieldTypes.Text;
        var op = condition.Operator;
        if (op == PrescriptionOperators.Exists) return hasActual && HasValue(actual);
        if (op == PrescriptionOperators.NotExists) return !hasActual || !HasValue(actual);
        if (op == PrescriptionOperators.EqualsOp) return hasActual && Matches(actual, condition.Value, type);
        if (op == PrescriptionOperators.NotEquals) return !hasActual || !Matches(actual, condition.Value, type);
        if (op == PrescriptionOperators.In)
            return hasActual && (condition.Values ?? []).Any(v => Matches(actual, v, type));
        if (op == PrescriptionOperators.NotIn)
            return !hasActual || !(condition.Values ?? []).Any(v => Matches(actual, v, type));
        if (op == PrescriptionOperators.GreaterThan) return hasActual && Compare(actual, condition.Value, type) > 0;
        if (op == PrescriptionOperators.LessThan) return hasActual && Compare(actual, condition.Value, type) < 0;
        return false;
    }

    public static bool HasValue(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Undefined or JsonValueKind.Null => false,
        JsonValueKind.String => !string.IsNullOrWhiteSpace(value.GetString()),
        JsonValueKind.Array => value.GetArrayLength() > 0,
        JsonValueKind.Object => value.EnumerateObject().Any(),
        _ => true
    };

    private static bool Matches(JsonElement actual, string? expected, string type)
    {
        if (expected is null) return false;
        if (actual.ValueKind == JsonValueKind.Array)
            return actual.EnumerateArray().Any(e => ScalarEquals(e, expected, type));
        return ScalarEquals(actual, expected, type);
    }

    private static bool ScalarEquals(JsonElement actual, string expected, string type)
    {
        switch (actual.ValueKind)
        {
            case JsonValueKind.True: return string.Equals(expected, "true", StringComparison.OrdinalIgnoreCase);
            case JsonValueKind.False: return string.Equals(expected, "false", StringComparison.OrdinalIgnoreCase);
            case JsonValueKind.Number:
                return decimal.TryParse(actual.GetRawText(), NumberStyles.Number, CultureInfo.InvariantCulture, out var an)
                    && decimal.TryParse(expected, NumberStyles.Number, CultureInfo.InvariantCulture, out var en)
                    && an == en;
            case JsonValueKind.String:
                var text = actual.GetString() ?? string.Empty;
                return string.Equals(text.Trim(), expected.Trim(), StringComparison.Ordinal);
            default:
                return false;
        }
    }

    private static int Compare(JsonElement actual, string? expected, string type)
    {
        if (expected is null) return 0;
        if (type == PrescriptionFieldTypes.Date)
        {
            if (actual.ValueKind != JsonValueKind.String) return 0;
            return DateOnly.TryParseExact(actual.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                       DateTimeStyles.None, out var a)
                && DateOnly.TryParseExact(expected, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                       DateTimeStyles.None, out var b)
                ? a.CompareTo(b) : 0;
        }
        if (type == PrescriptionFieldTypes.DateTime)
        {
            if (actual.ValueKind != JsonValueKind.String) return 0;
            return DateTimeOffset.TryParse(actual.GetString(), CultureInfo.InvariantCulture,
                       DateTimeStyles.RoundtripKind, out var a)
                && DateTimeOffset.TryParse(expected, CultureInfo.InvariantCulture,
                       DateTimeStyles.RoundtripKind, out var b)
                ? a.CompareTo(b) : 0;
        }
        decimal left;
        if (actual.ValueKind == JsonValueKind.Number)
        {
            if (!decimal.TryParse(actual.GetRawText(), NumberStyles.Number, CultureInfo.InvariantCulture, out left))
                return 0;
        }
        else if (actual.ValueKind == JsonValueKind.String)
        {
            if (!decimal.TryParse(actual.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out left))
                return 0;
        }
        else return 0;
        return decimal.TryParse(expected, NumberStyles.Number, CultureInfo.InvariantCulture, out var right)
            ? left.CompareTo(right) : 0;
    }
}
