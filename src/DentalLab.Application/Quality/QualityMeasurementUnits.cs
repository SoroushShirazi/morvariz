// Module 07: controlled measurement units + exact decimal parsing. Unit
// conversion is dimension-checked; incompatible dimensions are rejected rather
// than compared. Comparisons always use the unrounded decimal value.

using System.Globalization;

namespace DentalLab.Application.Quality;

public sealed record QualityUnitDefinition(
    string Code, string Dimension, decimal FactorToBase, decimal OffsetToBase);

public static class QualityMeasurementUnits
{
    private static readonly Dictionary<string, QualityUnitDefinition> Units = new(StringComparer.OrdinalIgnoreCase)
    {
        ["mm"] = new("mm", "Length", 1m, 0m),
        ["um"] = new("um", "Length", 0.001m, 0m),
        ["cm"] = new("cm", "Length", 10m, 0m),
        ["m"] = new("m", "Length", 1000m, 0m),
        ["deg"] = new("deg", "Angle", 1m, 0m),
        ["g"] = new("g", "Mass", 1m, 0m),
        ["mg"] = new("mg", "Mass", 0.001m, 0m),
        ["kg"] = new("kg", "Mass", 1000m, 0m),
        ["c"] = new("c", "Temperature", 1m, 0m),
        ["f"] = new("f", "Temperature", 5m / 9m, -160m / 9m),
        ["min"] = new("min", "Time", 60m, 0m),
        ["s"] = new("s", "Time", 1m, 0m),
        ["pct"] = new("pct", "Percent", 1m, 0m),
        ["ph"] = new("ph", "Ph", 1m, 0m),
        ["hz"] = new("hz", "Frequency", 1m, 0m),
        ["mpa"] = new("mpa", "Pressure", 1m, 0m),
        ["other"] = new("other", "Other", 1m, 0m),
    };

    private static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["µm"] = "um", ["μm"] = "um", ["micrometer"] = "um", ["micrometre"] = "um",
        ["millimeter"] = "mm", ["millimetre"] = "mm", ["centimeter"] = "cm", ["centimetre"] = "cm",
        ["°"] = "deg", ["degree"] = "deg", ["degrees"] = "deg",
        ["gram"] = "g", ["grams"] = "g", ["milligram"] = "mg", ["milligrams"] = "mg", ["kilogram"] = "kg",
        ["°c"] = "c", ["celsius"] = "c", ["degreec"] = "c",
        ["°f"] = "f", ["fahrenheit"] = "f", ["degreef"] = "f",
        ["minute"] = "min", ["minutes"] = "min", ["second"] = "s", ["seconds"] = "s",
        ["%"] = "pct", ["percent"] = "pct",
    };

    public static string? NormalizeCode(string? unit)
    {
        if (string.IsNullOrWhiteSpace(unit)) return null;
        var trimmed = unit.Trim();
        if (Aliases.TryGetValue(trimmed, out var aliased)) trimmed = aliased;
        return Units.TryGetValue(trimmed, out var def) ? def.Code : null;
    }

    public static QualityUnitDefinition? Find(string? unit)
    {
        var code = NormalizeCode(unit);
        return code is not null && Units.TryGetValue(code, out var def) ? def : null;
    }

    public static bool TryParseDecimal(string? raw, out decimal value, out string normalizedText, out string? error)
    {
        value = 0m;
        normalizedText = string.Empty;
        error = null;
        if (string.IsNullOrWhiteSpace(raw))
        {
            error = "A numeric value is required.";
            return false;
        }
        var chars = raw.Trim().ToCharArray();
        var sb = new System.Text.StringBuilder(chars.Length);
        var seenSeparator = false;
        for (var i = 0; i < chars.Length; i++)
        {
            var c = chars[i];
            if (c is >= '\u06F0' and <= '\u06F9') c = (char)('0' + (c - '\u06F0'));
            else if (c is >= '\u0660' and <= '\u0669') c = (char)('0' + (c - '\u0660'));
            if (c is '.' or '/' or ',' or '\u066B' or '\u060C')
            {
                // A single decimal separator is accepted in dot, Persian slash,
                // Arabic decimal or comma notation; grouped separators are rejected
                // rather than silently altering the measured value.
                if (seenSeparator)
                {
                    error = "Only one decimal separator is allowed.";
                    return false;
                }
                seenSeparator = true;
                sb.Append('.');
                continue;
            }
            if (c is '-' or '+')
            {
                if (sb.Length != 0) { error = "The sign is only allowed at the start."; return false; }
                sb.Append(c);
                continue;
            }
            if (c is < '0' or > '9')
            {
                error = "The value is not a valid decimal number.";
                return false;
            }
            sb.Append(c);
        }
        var normalized = sb.ToString().TrimStart('+');
        if (!decimal.TryParse(normalized, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out value))
        {
            error = "The value is not a valid decimal number.";
            return false;
        }
        var dot = normalized.IndexOf('.');
        var fraction = dot >= 0 ? normalized[(dot + 1)..] : string.Empty;
        if (fraction.Length > 10)
        {
            error = "The value exceeds supported storage precision (10 decimal places).";
            return false;
        }
        normalizedText = value.ToString(CultureInfo.InvariantCulture);
        return true;
    }

    public static int DecimalPlaces(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return 0;
        var trimmed = raw.Trim();
        var dot = -1;
        for (var i = 0; i < trimmed.Length; i++)
            if (trimmed[i] is '.' or '/' or '\u066B') dot = i;
        return dot < 0 ? 0 : trimmed.Length - dot - 1;
    }

    public static bool TryConvert(decimal value, string fromUnit, string toUnit, out decimal converted, out string? error)
    {
        converted = value;
        error = null;
        var from = Find(fromUnit);
        var to = Find(toUnit);
        if (from is null || to is null)
        {
            error = "Unknown measurement unit.";
            return false;
        }
        if (!string.Equals(from.Dimension, to.Dimension, StringComparison.Ordinal))
        {
            error = $"Incompatible units: {from.Code} ({from.Dimension}) cannot be compared to {to.Code} ({to.Dimension}).";
            return false;
        }
        if (string.Equals(from.Code, to.Code, StringComparison.Ordinal))
            return true;
        var @base = value * from.FactorToBase + from.OffsetToBase;
        converted = (@base - to.OffsetToBase) / to.FactorToBase;
        return true;
    }
}
