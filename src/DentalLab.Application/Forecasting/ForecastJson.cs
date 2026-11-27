// MP25: bounded JSON helpers for immutable run metadata.

using System.Text.Json;
using DentalLab.Application.Forecasting.Ports;
using DentalLab.Domain.Forecasting;

namespace DentalLab.Application.Forecasting;

internal static class ForecastJson
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static string SerializeMetrics(ForecastErrorMetrics? metrics) =>
        JsonSerializer.Serialize(metrics, Options);

    public static ForecastErrorMetrics? DeserializeMetrics(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<ForecastErrorMetrics>(json, Options); }
        catch (JsonException) { return null; }
    }

    public static string SerializeLimitations(IReadOnlyList<string> limitations) =>
        JsonSerializer.Serialize(limitations, Options);

    public static IReadOnlyList<string> DeserializeLimitations(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<List<string>>(json, Options) ?? []; }
        catch (JsonException) { return []; }
    }

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static T? Deserialize<T>(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return default;
        try { return JsonSerializer.Deserialize<T>(json, Options); }
        catch (JsonException) { return default; }
    }

    public static IReadOnlyList<ForecastPointView> ToPoints(IReadOnlyList<ForecastPoint> points, string unit) =>
        points.OrderBy(p => p.Ordinal).Select(p => new ForecastPointView(
            p.PeriodDate, p.PointValue, p.LowerValue, p.UpperValue, unit)).ToList();

    public static IReadOnlyList<ForecastRunRow> ToRows(IReadOnlyList<ForecastRun> runs) =>
        runs.Select(r => new ForecastRunRow(r.RunId, r.TargetKey, r.ScopeKind, r.ScopeId,
            r.HorizonDays, r.AsOfUtc, r.GeneratedAtUtc, r.Readiness, r.ModelVersion,
            r.SampleSize, DeserializeLimitations(r.LimitationsJson))).ToList();
}
