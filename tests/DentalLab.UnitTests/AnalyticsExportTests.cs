// Feature 44: pure rules for scheduled report execution and server CSV export.
// Formula-injection guard, invariant numbers, UTF-8 BOM, deterministic schedule
// occurrence (fixed UTC, no DST shift).

using System.Text;
using System.Text.Json;
using DentalLab.Application.Analytics;
using DentalLab.Domain.Analytics;

namespace DentalLab.UnitTests;

public sealed class AnalyticsExportTests
{
    private static ExecutedReport Report(params ExecutedSection[] sections) => new(
        Guid.NewGuid(), "Weekly operations", "production", "branch",
        new ReportFilters(null, null, null, null, null, null),
        new DateTimeOffset(2026, 11, 11, 10, 0, 0, TimeSpan.Zero), 2,
        "Executed from saved definition v2; current catalog v2.", sections);

    [Fact]
    public void Csv_Starts_With_Utf8_Bom_And_Header()
    {
        var bytes = ReportCsvExporter.ToCsv(Report(), DateTimeOffset.UtcNow).Content;
        Assert.True(bytes.Length > 3);
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes.Take(3).ToArray());
        var text = new UTF8Encoding(false).GetString(bytes, 3, bytes.Length - 3);
        Assert.StartsWith("section,path,value\r\n", text);
        Assert.Contains("report,name,Weekly operations", text);
    }

    [Fact]
    public void Text_Cells_Are_Formula_Guarded_And_Numbers_Are_Not()
    {
        var data = JsonSerializer.SerializeToElement(new
        {
            note = "=HYPERLINK(\"http://evil\")",
            plus = "+1",
            at = "@cmd",
            amount = -12.5m,
            count = 3,
            missing = (string?)null,
            flag = true
        });
        var export = ReportCsvExporter.ToCsv(Report(new ExecutedSection("executive", data)),
            DateTimeOffset.UtcNow);
        var text = Encoding.UTF8.GetString(export.Content);

        Assert.Contains("executive,note,\"'=HYPERLINK", text);
        Assert.Contains("executive,plus,'+1", text);
        Assert.Contains("executive,at,'@cmd", text);
        // Numeric cells keep their raw invariant value (negative is legitimate).
        Assert.Contains("executive,amount,-12.5", text);
        Assert.Contains("executive,count,3", text);
        Assert.Contains("executive,flag,true", text);
        Assert.Contains("executive,missing,\r\n", text);
        // Exactly one guard prefix; the original text stays readable inside the cell.
        Assert.Equal(1, text.Split("'=", StringSplitOptions.None).Length - 1);
        Assert.Contains("http://evil", text);
    }

    [Fact]
    public void Nested_Arrays_Flatten_With_Indices_And_Empty_Sections_Are_Explicit()
    {
        var data = JsonSerializer.SerializeToElement(new
        {
            byState = new[] { new { state = "Open", count = 2 }, new { state = "Done", count = 1 } }
        });
        var text = Encoding.UTF8.GetString(ReportCsvExporter.ToCsv(
            Report(new ExecutedSection("tasks", data),
                new ExecutedSection("empty", JsonSerializer.SerializeToElement(Array.Empty<object>()))),
            DateTimeOffset.UtcNow).Content);

        Assert.Contains("tasks,byState[0].state,Open", text);
        Assert.Contains("tasks,byState[1].count,1", text);
        Assert.Contains("empty,(empty),\r\n", text);
    }

    [Fact]
    public void Csv_Escapes_Commas_Quotes_And_Newlines()
    {
        var data = JsonSerializer.SerializeToElement(new { label = "a,b\"c\nd" });
        var text = Encoding.UTF8.GetString(ReportCsvExporter.ToCsv(
            Report(new ExecutedSection("s", data)), DateTimeOffset.UtcNow).Content);
        Assert.Contains("\"a,b\"\"c\nd\"", text);
    }

    [Fact]
    public void FileName_Is_Sanitized_And_Deterministic()
    {
        var export = ReportCsvExporter.ToCsv(Report(), new DateTimeOffset(2026, 11, 11, 9, 5, 0, TimeSpan.Zero));
        Assert.Equal("report-weekly-operations-20261111-0905.csv", export.FileName);
        Assert.Equal("text/csv; charset=utf-8", export.ContentType);
    }

    [Fact]
    public void Daily_Occurrence_Is_Next_0600_Utc()
    {
        var before = new DateTimeOffset(2026, 11, 11, 5, 0, 0, TimeSpan.Zero);
        var after = new DateTimeOffset(2026, 11, 11, 7, 30, 0, TimeSpan.Zero);
        Assert.Equal(new DateTimeOffset(2026, 11, 11, 6, 0, 0, TimeSpan.Zero),
            ReportRunService.NextOccurrence(ReportScheduleFrequencies.Daily, before));
        Assert.Equal(new DateTimeOffset(2026, 11, 12, 6, 0, 0, TimeSpan.Zero),
            ReportRunService.NextOccurrence(ReportScheduleFrequencies.Daily, after));
    }

    [Fact]
    public void Weekly_Occurrence_Is_Next_Monday_0600_Utc()
    {
        // 2026-11-11 is a Wednesday → next Monday is 2026-11-16.
        var now = new DateTimeOffset(2026, 11, 11, 12, 0, 0, TimeSpan.Zero);
        Assert.Equal(new DateTimeOffset(2026, 11, 16, 6, 0, 0, TimeSpan.Zero),
            ReportRunService.NextOccurrence(ReportScheduleFrequencies.Weekly, now));
        // Monday before 06:00 resolves to the same day.
        var monday = new DateTimeOffset(2026, 11, 16, 5, 0, 0, TimeSpan.Zero);
        Assert.Equal(new DateTimeOffset(2026, 11, 16, 6, 0, 0, TimeSpan.Zero),
            ReportRunService.NextOccurrence(ReportScheduleFrequencies.Weekly, monday));
    }

    [Fact]
    public void Filter_Parsing_Rejects_Inverted_Ranges_And_Accepts_Approved_Keys()
    {
        var inverted = ReportExecutionService.ParseFilters("{\"from\":\"2026-02-01\",\"to\":\"2026-01-01\"}");
        Assert.True(inverted.IsFailure);
        var valid = ReportExecutionService.ParseFilters(
            "{\"branchId\":\"" + Guid.Empty + "\",\"from\":\"2026-01-01\",\"to\":\"2026-01-31\"}");
        Assert.True(valid.IsSuccess);
        Assert.Equal(new DateOnly(2026, 1, 31), valid.Value.To);
    }

    [Fact]
    public void Guard_Trims_Leading_Whitespace_Before_Testing_Prefix()
    {
        // Leading spaces, tabs, CR and LF must not bypass the guard; the single
        // "'" prefix is prepended while the original text stays readable.
        foreach (var risky in new[] { " =cmd", "  +1", "\t@cmd", "\r=formula", "\n-5" })
        {
            var guarded = ReportCsvExporter.Guard(risky);
            Assert.StartsWith("'", guarded);
            Assert.Equal(risky, guarded.Substring(1));
            Assert.DoesNotContain("''", guarded);
        }

        // Benign text (even with leading spaces) and blanks stay unguarded.
        Assert.Equal("  safe", ReportCsvExporter.Guard("  safe"));
        Assert.Equal(string.Empty, ReportCsvExporter.Guard(string.Empty));
        Assert.Equal("   ", ReportCsvExporter.Guard("   "));
    }

    [Fact]
    public void Guard_Applies_To_Section_And_Path_Cells_With_Single_Prefix()
    {
        // A value that already carries the guard keeps exactly one prefix.
        Assert.Equal("'=x", ReportCsvExporter.Guard("=x"));
        Assert.Equal("'=x", ReportCsvExporter.Guard("'=x"));
        Assert.DoesNotContain("''=", ReportCsvExporter.Guard("'=x"));

        var data = JsonSerializer.SerializeToElement(
            new Dictionary<string, string?> { ["=cmd"] = "=payload" });
        var text = Encoding.UTF8.GetString(ReportCsvExporter.ToCsv(
            Report(new ExecutedSection("=sec", data)), DateTimeOffset.UtcNow).Content);
        Assert.Contains("'=sec", text);
        Assert.Contains("'=cmd", text);
        Assert.Contains("'=payload", text);
        Assert.DoesNotContain("''=", text);
    }
}
