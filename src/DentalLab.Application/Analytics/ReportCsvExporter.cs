// Feature 44: server-side CSV export of an executed report. The same
// ExecutedReport the caller can see is flattened losslessly into long-form
// rows (section, path, value). Strings are formula-guarded (leading = + - @
// TAB CR) so spreadsheet apps cannot execute them; numbers keep their raw
// invariant text so precision is never rounded.

using System.Globalization;
using System.Text;
using System.Text.Json;

namespace DentalLab.Application.Analytics;

public sealed record ReportExport(string FileName, byte[] Content, string ContentType);

public static class ReportCsvExporter
{
    public static ReportExport ToCsv(ExecutedReport report, DateTimeOffset generatedAtUtc)
    {
        var sb = new StringBuilder();
        sb.Append("section,path,value\r\n");
        Row(sb, "report", "name", Guard(report.Name));
        Row(sb, "report", "reportType", Guard(report.ReportType));
        Row(sb, "report", "dimension", Guard(report.Dimension ?? string.Empty));
        Row(sb, "report", "generatedAtUtc", report.GeneratedAtUtc.ToString("O", CultureInfo.InvariantCulture));
        Row(sb, "report", "metricVersion", report.MetricVersion.ToString(CultureInfo.InvariantCulture));
        Row(sb, "report", "note", Guard(report.Note));

        foreach (var section in report.Sections)
        {
            var before = sb.Length;
            Flatten(sb, section.Name, string.Empty, section.Data);
            if (sb.Length == before) Row(sb, section.Name, "(empty)", string.Empty);
        }

        var preamble = Encoding.UTF8.GetPreamble();
        var body = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(sb.ToString());
        var bytes = new byte[preamble.Length + body.Length];
        preamble.CopyTo(bytes, 0);
        body.CopyTo(bytes, preamble.Length);
        return new ReportExport(
            $"report-{Slug(report.Name)}-{generatedAtUtc.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture)}.csv",
            bytes,
            "text/csv; charset=utf-8");
    }

    private static void Flatten(StringBuilder sb, string section, string path, JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                    Flatten(sb, section, path.Length == 0 ? property.Name : $"{path}.{property.Name}", property.Value);
                break;
            case JsonValueKind.Array:
                var index = 0;
                foreach (var item in element.EnumerateArray())
                    Flatten(sb, section, $"{path}[{index++}]", item);
                break;
            case JsonValueKind.String:
                Row(sb, section, path, Guard(element.GetString() ?? string.Empty));
                break;
            case JsonValueKind.Number:
                Row(sb, section, path, element.GetRawText());
                break;
            case JsonValueKind.True:
                Row(sb, section, path, "true");
                break;
            case JsonValueKind.False:
                Row(sb, section, path, "false");
                break;
            case JsonValueKind.Null:
            case JsonValueKind.Undefined:
                Row(sb, section, path, string.Empty);
                break;
            default:
                Row(sb, section, path, Guard(element.GetRawText()));
                break;
        }
    }

    /// <summary>Spreadsheet formula-injection guard. Only applied to text cells;
    /// numeric cells keep their raw invariant representation. Trims leading
    /// whitespace before testing so " =cmd" cannot bypass the guard.</summary>
    public static string Guard(string value)
    {
        if (string.IsNullOrEmpty(value)) return value;
        var t = value.AsSpan().TrimStart();
        return t.Length > 0 && t[0] is '=' or '+' or '-' or '@' or '\t' or '\r' or '\n'
            ? "'" + value
            : value;
    }

    private static void Row(StringBuilder sb, string section, string path, string value)
    {
        sb.Append(Cell(Guard(section))).Append(',')
          .Append(Cell(Guard(path))).Append(',')
          .Append(Cell(value)).Append("\r\n");
    }

    private static string Cell(string value) =>
        value.IndexOfAny(['"', ',', '\r', '\n']) < 0
            ? value
            : "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    private static string Slug(string name)
    {
        var sb = new StringBuilder();
        foreach (var ch in name)
        {
            if (char.IsLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch));
            else if (ch is ' ' or '-' or '_') sb.Append('-');
            if (sb.Length >= 60) break;
        }
        var slug = sb.ToString().Trim('-');
        return slug.Length == 0 ? "saved" : slug;
    }
}
