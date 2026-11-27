// MP25: typed Copilot forecasting tool. It explains only structured results
// from the forecasting services; it never asks a language model to calculate a
// forecast and it never mutates production state.

using System.Globalization;
using DentalLab.Application.Forecasting;
using DentalLab.Application.Identity;
using DentalLab.Domain.Forecasting;

namespace DentalLab.Application.AI;

public sealed class CopilotForecastingTool(
    ForecastReadinessService readiness,
    VolumeForecastService volume,
    IndividualForecastService individual,
    DelayRiskForecastService delay) : ICopilotTool
{
    public string Intent => CopilotIntent.Forecasting;
    public string Permission => "tasks.read";

    public async Task<CopilotToolResult> ExecuteAsync(
        MembershipContext ctx, CopilotToolRequest request, CancellationToken ct = default)
    {
        if (!ctx.Has(Permission))
            return new CopilotDraft(Intent, request.Lang, "title.forecast").Forbidden(Permission);
        var draft = new CopilotDraft(Intent, request.Lang, "title.forecast")
            .Base(missing: false, redaction: false);
        draft.Limitations.Add(CopilotText.P(request.Lang, "limit.forecast"));

        if (request.TaskId is not null)
        {
            var estimate = await individual.GenerateAsync(ctx, request.TaskId.Value,
                persist: false, ct: ct);
            if (estimate.IsFailure)
            {
                if (estimate.Error!.Code == "forbidden") return draft.Forbidden(Permission);
                return draft.Build(CopilotText.F(request.Lang, "answer.forecastUnavailable",
                    estimate.Error.Message));
            }
            var value = estimate.Value;
            if (!value.RemainingPointHours.HasValue)
            {
                var reason = value.Readiness == ForecastReadinessStates.InsufficientHistory
                    ? "insufficient comparable history"
                    : value.BlockedReason ?? "current state cannot be estimated";
                return draft.Build(CopilotText.F(request.Lang, "answer.forecastUnavailable", reason));
            }
            draft.Facts.Add(new CopilotFact(value.TaskId.ToString(),
                AiRedaction.Truncate(value.Title, 80),
                $"{Fmt(value.RemainingPointHours)} h · {Fmt(value.RemainingLowerHours)}–{Fmt(value.RemainingUpperHours)} h",
                "baseline"));
            draft.Facts.Add(new CopilotFact("state", "Current state", value.Status, "verified"));
            if (value.DueDate.HasValue)
                draft.Facts.Add(new CopilotFact("due", "Recorded due date",
                    value.DueDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), "verified"));
            draft.Sources.Add(new CopilotSource("forecast", value.TaskId.ToString(),
                AiRedaction.Truncate(value.Title, 120),
                CopilotRoutes.Forecasting(ctx.OrgId, value.TaskId), value.AsOfUtc));
            draft.Suggestions.Add(new CopilotSuggestion(
                CopilotText.P(request.Lang, "sug.forecast"),
                CopilotText.P(request.Lang, "sug.forecast")));
            return draft.Build(CopilotText.F(request.Lang, "answer.forecastIndividual",
                AiRedaction.Truncate(value.Title, 80), Fmt(value.RemainingPointHours),
                Fmt(value.RemainingLowerHours), Fmt(value.RemainingUpperHours)));
        }

        var readinessResult = await readiness.GetAsync(ctx, ct);
        if (readinessResult.IsFailure)
        {
            if (readinessResult.Error!.Code == "forbidden") return draft.Forbidden(Permission);
            return draft.Build(CopilotText.F(request.Lang, "answer.forecastUnavailable",
                readinessResult.Error.Message));
        }
        var ops = readinessResult.Value.FirstOrDefault(r =>
            r.TargetKey == Domain.Forecasting.ForecastTargets.CompletedOperations);
        foreach (var row in readinessResult.Value.Where(r => r.TargetKey != "capacity"))
            draft.Facts.Add(new CopilotFact(row.TargetKey,
                CopilotText.P(request.Lang, $"fact.target.{row.TargetKey}"), row.State, "verified"));

        if (ops is null || ops.State is Domain.Forecasting.ForecastReadinessStates.InsufficientHistory
            or Domain.Forecasting.ForecastReadinessStates.NotInstrumented
            or Domain.Forecasting.ForecastReadinessStates.NotSupported)
        {
            return draft.Build(CopilotText.F(request.Lang, "answer.forecastUnavailable",
                ops?.State ?? "no production completion history"));
        }

        var forecast = await volume.GenerateAsync(ctx,
            Domain.Forecasting.ForecastTargets.CompletedOperations, 7, persist: false, ct: ct);
        if (forecast.IsFailure)
            return draft.Build(CopilotText.F(request.Lang, "answer.forecastUnavailable",
                forecast.Error.Message));
        var total = forecast.Value.Forecast.Sum(p => p.Point);
        var lower = forecast.Value.Forecast.Sum(p => p.Lower ?? p.Point);
        var upper = forecast.Value.Forecast.Sum(p => p.Upper ?? p.Point);
        draft.Facts.Add(new CopilotFact("forecastTotal",
            CopilotText.P(request.Lang, "fact.forecast7d"),
            $"{Fmt(total)} ({Fmt(lower)}–{Fmt(upper)})", "forecast"));
        draft.Facts.Add(new CopilotFact("readiness", "Readiness", forecast.Value.Readiness, "verified"));
        if (forecast.Value.Metrics is { } m)
            draft.Facts.Add(new CopilotFact("mae", "Backtest MAE",
                m.Mae.HasValue ? Fmt(m.Mae) : "unavailable", "verified"));
        draft.Sources.Add(new CopilotSource("forecast", "completed-operations",
            "Production forecast", CopilotRoutes.Forecasting(ctx.OrgId), forecast.Value.AsOfUtc));

        var delayResult = await delay.GetAsync(ctx, ct);
        if (delayResult.IsSuccess && delayResult.Value.Rows.Count > 0)
        {
            var d = delayResult.Value;
            draft.Facts.Add(new CopilotFact("delay",
                CopilotText.P(request.Lang, "fact.delayDue"),
                $"{d.TasksWithDueDate} · projected beyond {d.ProjectedBeyondDueDate}", "forecast"));
            draft.Sources.Add(new CopilotSource("forecast", "delay-risk",
                "Delay risk", CopilotRoutes.Forecasting(ctx.OrgId), d.AsOfUtc));
        }
        draft.Suggestions.Add(new CopilotSuggestion(
            CopilotText.P(request.Lang, "sug.forecast"),
            CopilotText.P(request.Lang, "sug.forecast")));
        return draft.Build(CopilotText.F(request.Lang, "answer.forecast",
            Fmt(total), "7", Fmt(lower), Fmt(upper), forecast.Value.Readiness));
    }

    private static string Fmt(double? value) =>
        value.HasValue ? value.Value.ToString("0.#", CultureInfo.InvariantCulture) : "—";
}
