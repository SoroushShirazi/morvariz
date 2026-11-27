// Monitors reliability kernel (INITIATIVE 4 / SRE workstream).
//
// Shared by the four BackgroundService monitors (automation scheduler, report
// schedule, case tracking, SaaS billing):
//   - MonitorTickGate: in-process single-flight. A tick that finds the previous
//     tick still running skips instead of overlapping. Cross-HOST single-flight
//     is owned by the durable layer per monitor (idempotency keys, RowVersion
//     claims, dedupe keys) — see docs/engineering/monitors-reliability.md.
//   - MonitorBatch: per-item isolation so one poison item cannot kill a tick.
//   - MonitorHeartbeat: in-memory ledger of last success/failure/duration per
//     monitor, consumed by MonitorHealthCheck and by tests.
//   - MonitorHealthCheck: readiness-adjacent probe. It reports Degraded (never
//     Unhealthy) for stale/failing monitors; it is deliberately NOT part of the
//     /health/ready gate (monitors are not on the request path — failing
//     readiness would remove a healthy API from rotation).
//
// Tenant posture: monitors fan out across tenants and MUST NOT open an ambient
// tenant scope. Every data touch passes the tenant explicitly (stores use
// IgnoreQueryFilters + explicit OrgId predicates, M04 convention). Single-tenant
// job handlers (e.g. ReportRunJobHandler) do the opposite: they open an
// explicit scope for the queued tenant before touching data.

using System.Collections.Concurrent;
using System.Diagnostics;
using DentalLab.Application.Tenancy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;

namespace DentalLab.Infrastructure.Health;

public sealed record MonitorTickStatus(
    DateTimeOffset? LastStartUtc,
    DateTimeOffset? LastSuccessUtc,
    DateTimeOffset? LastFailureUtc,
    DateTimeOffset? LastSkippedOverlappingUtc,
    TimeSpan? LastDuration,
    int ConsecutiveFailures,
    long TotalTicks,
    long TotalFailures);

/// <summary>In-memory per-monitor tick ledger. Static because monitors are
/// singletons-per-host and the health probe is resolved independently; no DI
/// registration required. ResetForTests is test-only.</summary>
public static class MonitorHeartbeat
{
    /// <summary>A monitor with no successful tick inside this window is
    /// reported stale. Three times the longest monitor interval (5 min).</summary>
    public static TimeSpan StaleAfter { get; set; } = TimeSpan.FromMinutes(15);

    private static readonly ConcurrentDictionary<string, MonitorTickStatus> States = new();

    public static void RecordStart(string monitor, DateTimeOffset? atUtc = null) =>
        States.AddOrUpdate(monitor,
            _ => new MonitorTickStatus(atUtc ?? DateTimeOffset.UtcNow, null, null, null, null, 0, 1, 0),
            (_, s) => s with
            {
                LastStartUtc = atUtc ?? DateTimeOffset.UtcNow,
                TotalTicks = s.TotalTicks + 1
            });

    public static void RecordSuccess(string monitor, TimeSpan duration, DateTimeOffset? atUtc = null) =>
        States.AddOrUpdate(monitor,
            _ => new MonitorTickStatus(null, atUtc ?? DateTimeOffset.UtcNow, null, null, duration, 0, 1, 0),
            (_, s) => s with
            {
                LastSuccessUtc = atUtc ?? DateTimeOffset.UtcNow,
                LastDuration = duration,
                ConsecutiveFailures = 0,
                TotalTicks = s.TotalTicks + 1
            });

    public static void RecordFailure(string monitor, DateTimeOffset? atUtc = null) =>
        States.AddOrUpdate(monitor,
            _ => new MonitorTickStatus(null, null, atUtc ?? DateTimeOffset.UtcNow, null, null, 1, 1, 1),
            (_, s) => s with
            {
                LastFailureUtc = atUtc ?? DateTimeOffset.UtcNow,
                ConsecutiveFailures = s.ConsecutiveFailures + 1,
                TotalTicks = s.TotalTicks + 1,
                TotalFailures = s.TotalFailures + 1
            });

    public static void RecordSkippedOverlapping(string monitor, DateTimeOffset? atUtc = null) =>
        States.AddOrUpdate(monitor,
            _ => new MonitorTickStatus(null, null, null, atUtc ?? DateTimeOffset.UtcNow, null, 0, 1, 0),
            (_, s) => s with
            {
                LastSkippedOverlappingUtc = atUtc ?? DateTimeOffset.UtcNow,
                TotalTicks = s.TotalTicks + 1
            });

    public static bool TryGet(string monitor, out MonitorTickStatus? status) =>
        States.TryGetValue(monitor, out status);

    public static IReadOnlyDictionary<string, MonitorTickStatus> Snapshot() =>
        new Dictionary<string, MonitorTickStatus>(States);

    public static void ResetForTests() => States.Clear();
}

/// <summary>In-process non-reentrant tick gate. TryEnter returns false when a
/// tick for the same monitor is already running; the caller must skip (and
/// record the skip) instead of overlapping. Cross-process races are handled by
/// the durable layer, not here.</summary>
public static class MonitorTickGate
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Gates = new();
    private static readonly object Sync = new();

    public static bool TryEnter(string monitor, out IDisposable lease)
    {
        // GetOrAdd's factory may run concurrently for the same key and hand
        // different semaphores to racers (proven by
        // TickGate_Allows_Exactly_One_Concurrent_Entrant); the lock keeps one
        // canonical gate per monitor.
        SemaphoreSlim gate;
        lock (Sync) gate = Gates.GetOrAdd(monitor, _ => new SemaphoreSlim(1, 1));
        if (!gate.Wait(0))
        {
            lease = NullLease.Instance;
            return false;
        }
        lease = new ReleaseLease(gate);
        return true;
    }

    private sealed class ReleaseLease(SemaphoreSlim gate) : IDisposable
    {
        private bool _disposed;
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            gate.Release();
        }
    }

    private sealed class NullLease : IDisposable
    {
        public static readonly NullLease Instance = new();
        public void Dispose() { }
    }
}

/// <summary>Per-item tick isolation: one poison item is logged and counted, the
/// rest of the batch still runs. Cancellation is always honoured immediately.
/// Returns (succeeded, failed).</summary>
public static class MonitorBatch
{
    public static async Task<(int Succeeded, int Failed)> ForEachIsolatedAsync<T>(
        string monitor,
        IEnumerable<T> items,
        Func<T, CancellationToken, Task> action,
        Func<T, string> describe,
        ILogger logger,
        CancellationToken ct)
    {
        var succeeded = 0;
        var failed = 0;
        foreach (var item in items)
        {
            ct.ThrowIfCancellationRequested();
            var label = describe(item);
            try
            {
                var sw = Stopwatch.StartNew();
                await action(item, ct).ConfigureAwait(false);
                sw.Stop();
                succeeded++;
                logger.LogDebug("{Monitor} item {Item} processed in {DurationMs}ms.",
                    monitor, label, sw.ElapsedMilliseconds);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                failed++;
                logger.LogWarning(ex, "{Monitor} item {Item} failed; continuing with remaining items.",
                    monitor, label);
            }
        }
        return (succeeded, failed);
    }
}

/// <summary>Defense-in-depth tenant guard for fan-out monitors. Resolves the
/// ambient scope and logs a warning if a tenant leaked in (e.g. AsyncLocal
/// flow from a request thread). Monitors must never BeginScope: they iterate
/// many tenants and every store call already carries the tenant explicitly.</summary>
public static class MonitorTenantGuard
{
    public static void WarnIfAmbientTenantLeaks(IServiceProvider services, string monitor, ILogger logger)
    {
        var tenantScope = services.GetRequiredService<ITenantScope>();
        if (tenantScope.CurrentTenantId is not null)
            logger.LogWarning(
                "{Monitor} batch started with an ambient tenant {TenantId}; monitors fan out " +
                "across tenants and must run scope-free with explicit tenant arguments.",
                monitor, tenantScope.CurrentTenantId);
    }
}

/// <summary>Monitor health probe. Healthy when every observed monitor ticked
/// successfully recently; Degraded when a monitor is stale or repeatedly
/// failing. Never Unhealthy: monitors are background workers, not request-path
/// dependencies — see the readiness decision in
/// docs/engineering/monitors-reliability.md. Wire explicitly, e.g.
/// services.AddHealthChecks().AddCheck&lt;MonitorHealthCheck&gt;("monitors",
/// tags: ["monitors"]) with a /health/monitors endpoint; do NOT add the
/// "ready" tag.</summary>
public sealed class MonitorHealthCheck : IHealthCheck
{
    /// <summary>Failures in a row before a monitor counts as failing.</summary>
    public const int FailureThreshold = 3;

    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var snapshot = MonitorHeartbeat.Snapshot();
        if (snapshot.Count == 0)
            return Task.FromResult(HealthCheckResult.Healthy("No monitor ticks recorded yet."));

        var now = DateTimeOffset.UtcNow;
        var problems = new List<string>();
        var data = new Dictionary<string, object>();
        foreach (var (monitor, status) in snapshot.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            data[$"{monitor}.consecutiveFailures"] = status.ConsecutiveFailures;
            data[$"{monitor}.totalTicks"] = status.TotalTicks;
            data[$"{monitor}.totalFailures"] = status.TotalFailures;
            if (status.LastSuccessUtc is not null)
                data[$"{monitor}.lastSuccessUtc"] = status.LastSuccessUtc.Value;
            if (status.LastDuration is not null)
                data[$"{monitor}.lastDurationMs"] = status.LastDuration.Value.TotalMilliseconds;

            if (status.ConsecutiveFailures >= FailureThreshold)
            {
                problems.Add($"{monitor} failed {status.ConsecutiveFailures} times in a row.");
                continue;
            }
            if (status.LastSuccessUtc is null)
                continue; // Ticked but never succeeded yet (e.g. only skips so far).
            if (now - status.LastSuccessUtc > MonitorHeartbeat.StaleAfter)
                problems.Add($"{monitor} last succeeded at {status.LastSuccessUtc:O} (stale).");
        }

        return Task.FromResult(problems.Count == 0
            ? HealthCheckResult.Healthy($"All {snapshot.Count} observed monitor(s) are current.", data)
            : HealthCheckResult.Degraded(string.Join(" ", problems), data: data));
    }
}
