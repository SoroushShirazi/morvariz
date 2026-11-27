// MP21: audit-counted AI budget enforcement (ADR-0020 cost-blowout mitigation).
// Daily requests come from the audit Total for "ai.copilot-asked" in the UTC
// day; monthly input chars sum the inputChars= tokens the copilot writes into
// its own audit detail. Metadata only: prompts and payloads are never read.
//
// RACE CONTRACT (read this before "optimizing" the locking):
// - CheckAsync is advisory: audit counting has no row to lock, so two
//   concurrent checks can both observe "allowed". CopilotService uses it only
//   as an early deny.
// - TryReserveAsync is ATOMIC within this process: per-org serialization plus
//   a short-lived in-memory hold ledger, so N racing composers can never take
//   more than the cap. The hold is released by ReleaseAsync once the real
//   audit row is persisted; holds expire (HoldTtl) so a crashed request can
//   never wedge the org. Cross-instance races (two API replicas) remain
//   best-effort — the ledger is per-process by design; see ai-providers.md.
// - Monthly pagination is FAIL-CLOSED: if the org has more rows than
//   MaxPages * PageSize, we cannot prove the budget holds, so we deny rather
//   than undercount and blow the budget.

using System.Collections.Concurrent;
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

    /// <summary>How long a reservation hold survives without a ReleaseAsync.
    /// Long enough to cover compose+audit write, short enough that a crashed
    /// request cannot wedge the org. Uses IClock so tests control time.</summary>
    private static readonly TimeSpan HoldTtl = TimeSpan.FromMinutes(5);

    // Single-process atomicity primitives. Static: every scoped guard in this
    // process serializes on the same per-org gate and observes the same holds.
    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> Gates = new();
    private static readonly ConcurrentDictionary<Guid, Hold> Holds = new();
    private sealed record Hold(int Count, long InputChars, DateTimeOffset ExpiresAtUtc);

    public Task<AiBudgetDecision> CheckAsync(
        Guid orgId, int estimatedInputChars, CancellationToken ct = default) =>
        CheckInternalAsync(orgId, estimatedInputChars, ct);

    public async Task<AiBudgetDecision> TryReserveAsync(
        Guid orgId, int estimatedInputChars, CancellationToken ct = default)
    {
        var gate = Gates.GetOrAdd(orgId, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            PruneExpired();
            var decision = await CheckInternalAsync(orgId, estimatedInputChars, ct).ConfigureAwait(false);
            if (!decision.Allowed) return decision;
            var estimate = Math.Max(0, estimatedInputChars);
            var now = clock.UtcNow;
            Holds.AddOrUpdate(orgId,
                static (_, state) => new Hold(1, state.Estimate, state.Now + HoldTtl),
                static (_, existing, state) => state.Now >= existing.ExpiresAtUtc
                    ? new Hold(1, state.Estimate, state.Now + HoldTtl)
                    : new Hold(existing.Count + 1, existing.InputChars + state.Estimate, state.Now + HoldTtl),
                (Estimate: estimate, Now: now));
            return decision;
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task ReleaseAsync(
        Guid orgId, int estimatedInputChars, CancellationToken ct = default)
    {
        // Releases share the reservation gate. A read/TryUpdate sequence here
        // raced TryReserveAsync and silently leaked holds when its CAS lost;
        // serializing both sides makes reserve+release a balanced ledger.
        // Cancellation is deliberately ignored after the real usage row has
        // been persisted: failure to release only over-counts until HoldTtl.
        var estimate = Math.Max(0, estimatedInputChars);
        var gate = Gates.GetOrAdd(orgId, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(CancellationToken.None).ConfigureAwait(false);
        try
        {
            if (!Holds.TryGetValue(orgId, out var existing)) return;
            var now = clock.UtcNow;
            if (now >= existing.ExpiresAtUtc)
            {
                Holds.TryRemove(orgId, out _);
                return;
            }
            var next = new Hold(
                Math.Max(0, existing.Count - 1),
                Math.Max(0, existing.InputChars - estimate),
                existing.ExpiresAtUtc);
            if (next.Count == 0 && next.InputChars == 0) Holds.TryRemove(orgId, out _);
            else Holds[orgId] = next;
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<AiBudgetDecision> CheckInternalAsync(
        Guid orgId, int estimatedInputChars, CancellationToken ct)
    {
        var policy = options.Value;
        if (!policy.AiEnabled)
            return new(false, "disabled", 0, policy.DailyRequestCap, 0, policy.MonthlyInputCharBudget);
        var estimate = Math.Max(0, estimatedInputChars);
        var hold = LiveHold(orgId);
        var now = clock.UtcNow;
        var dayStart = new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, TimeSpan.Zero);
        var daily = await reader.QueryAsync(
            orgId, CopilotAskedAction, dayStart, null, 1, 1, ct).ConfigureAwait(false);
        // Audit Total counts persisted rows; the in-memory hold counts racing
        // composers that passed the gate but have not persisted yet.
        var dailyUsed = daily.Total + hold.Count;
        if (dailyUsed >= policy.DailyRequestCap)
            return new(false, "daily-cap", dailyUsed, policy.DailyRequestCap, hold.InputChars, policy.MonthlyInputCharBudget);
        var monthStart = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
        long used = 0;
        var truncated = false;
        for (var page = 1; page <= MaxPages; page++)
        {
            var slice = await reader.QueryAsync(
                orgId, CopilotAskedAction, monthStart, null, page, PageSize, ct).ConfigureAwait(false);
            foreach (var entry in slice.Items)
                used += ParseInputChars(entry.Detail);
            if (slice.Items.Count < PageSize) break;
            if (used + hold.InputChars + estimate > policy.MonthlyInputCharBudget) break;
            if (page == MaxPages) truncated = true;
        }
        used += hold.InputChars;
        // Fail closed: with a truncated scan we cannot prove the budget
        // holds, and silently undercounting would blow the cost cap.
        if (truncated)
            return new(false, "monthly-budget", dailyUsed, policy.DailyRequestCap, used, policy.MonthlyInputCharBudget);
        if (used + estimate > policy.MonthlyInputCharBudget)
            return new(false, "monthly-budget", dailyUsed, policy.DailyRequestCap, used, policy.MonthlyInputCharBudget);
        return new(true, null, dailyUsed, policy.DailyRequestCap, used, policy.MonthlyInputCharBudget);
    }

    private Hold LiveHold(Guid orgId)
    {
        if (Holds.TryGetValue(orgId, out var hold) && clock.UtcNow < hold.ExpiresAtUtc)
            return hold;
        return new Hold(0, 0, DateTimeOffset.MinValue);
    }

    private void PruneExpired()
    {
        var now = clock.UtcNow;
        foreach (var kv in Holds)
        {
            if (now >= kv.Value.ExpiresAtUtc)
                Holds.TryRemove(kv.Key, out _);
        }
        // Never evict LIVE holds to bound memory: a forgotten reservation is
        // available budget and would reopen the exact overspend race. Live
        // entries are removed by ReleaseAsync; expired entries are pruned above.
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
