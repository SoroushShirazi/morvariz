// MP21: audit-counted AI budget enforcement (ADR-0020 cost-blowout mitigation).
// Daily requests come from the audit Total for "ai.copilot-asked" in the UTC
// day; monthly input chars sum the inputChars= tokens the copilot writes into
// its own audit detail. Metadata only: prompts and payloads are never read.

using DentalLab.Application.AI;
using DentalLab.Application.Audit;
using DentalLab.Domain.Common;
using Microsoft.Extensions.Options;

namespace DentalLab.Infrastructure.AI;

public sealed class EfAiBudgetGuard(
    IAuditReader reader,
    IOptions<AiPolicyOptions> options,
    IClock clock) : IAiBudgetGuard
{
    private const string CopilotAskedAction = "ai.copilot-asked";
    private const int PageSize = 500;
    private const int MaxPages = 40;
    private const string InputCharsToken = "inputChars=";

    public async Task<AiBudgetDecision> CheckAsync(
        Guid orgId, int estimatedInputChars, CancellationToken ct = default)
    {
        var policy = options.Value;
        if (!policy.AiEnabled)
            return new(false, "disabled", 0, policy.DailyRequestCap, 0, policy.MonthlyInputCharBudget);
        var estimate = Math.Max(0, estimatedInputChars);
        var now = clock.UtcNow;
        var dayStart = new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, TimeSpan.Zero);
        var daily = await reader.QueryAsync(
            orgId, CopilotAskedAction, dayStart, null, 1, 1, ct).ConfigureAwait(false);
        if (daily.Total >= policy.DailyRequestCap)
            return new(false, "daily-cap", daily.Total, policy.DailyRequestCap, 0, policy.MonthlyInputCharBudget);
        var monthStart = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
        long used = 0;
        for (var page = 1; page <= MaxPages; page++)
        {
            var slice = await reader.QueryAsync(
                orgId, CopilotAskedAction, monthStart, null, page, PageSize, ct).ConfigureAwait(false);
            foreach (var entry in slice.Items)
                used += ParseInputChars(entry.Detail);
            if (slice.Items.Count < PageSize) break;
            if (used + estimate > policy.MonthlyInputCharBudget) break;
        }
        if (used + estimate > policy.MonthlyInputCharBudget)
            return new(false, "monthly-budget", daily.Total, policy.DailyRequestCap, used, policy.MonthlyInputCharBudget);
        return new(true, null, daily.Total, policy.DailyRequestCap, used, policy.MonthlyInputCharBudget);
    }

    internal static long ParseInputChars(string? detail)
    {
        if (string.IsNullOrEmpty(detail)) return 0;
        var idx = detail.IndexOf(InputCharsToken, StringComparison.Ordinal);
        if (idx < 0) return 0;
        var span = detail.AsSpan(idx + InputCharsToken.Length);
        long value = 0;
        var digits = 0;
        foreach (var ch in span)
        {
            if (ch is < '0' or > '9') break;
            value = value * 10 + (ch - '0');
            digits++;
            if (value > 100_000_000) break;
        }
        return digits == 0 ? 0 : value;
    }
}
