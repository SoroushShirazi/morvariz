// Feature 37: bounded delay monitor. There is no scheduling/outbox event today
// for calendar passage, so this worker evaluates only active cases that carry
// an authoritative due date and asks the tracking service to materialize an
// idempotent delay notification. It never changes Case, task, quality or
// shipment state. Disabled in focused test hosts via Tracking:MonitorEnabled.
//
// Reliability contract (see docs/engineering/monitors-reliability.md):
// - Single-flight: in-process ticks never overlap (MonitorTickGate). Cross-host
//   overlap is harmless: evaluation is read-only and notifications carry a
//   dedupe key, so a concurrent host re-evaluating the same case writes
//   nothing twice (at-least-once evaluation, exactly-once artifacts).
// - Catch-up: none needed — evaluation is stateless. A missed pass simply runs
//   on the next interval; delay/resolved notifications converge.
// - Isolation: per-case try/catch via MonitorBatch; one poison case (or clinic)
//   is logged with its case id and the rest still run. Batch cap 200 keeps a
//   tick bounded; the list is ordered by the store, remainder runs next pass.
// - Tenant: fan-out across orgs; runs scope-free with explicit (OrgId, CaseId)
//   arguments. Never BeginScope here.
// - Shutdown: cancellation is checked before every case and inside the delay.

using System.Diagnostics;
using DentalLab.Application.Portal;
using DentalLab.Application.Portal.Ports;
using DentalLab.Infrastructure.Health;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DentalLab.Infrastructure.Processing;

public sealed class CaseTrackingMonitor(
    IServiceScopeFactory scopes,
    IConfiguration configuration,
    ILogger<CaseTrackingMonitor> logger) : BackgroundService
{
    public const string MonitorName = "case-tracking";
    private const int BatchCap = 200;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue("Tracking:MonitorEnabled", true))
        {
            logger.LogInformation("Case tracking delay monitor is disabled by configuration.");
            return;
        }
        var configured = configuration.GetValue("Tracking:MonitorIntervalSeconds", 300);
        var interval = TimeSpan.FromSeconds(Math.Clamp(configured, 30, 3600));
        try { await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken); }
        catch (OperationCanceledException) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            await RunTickAsync(stoppingToken);
            try { await Task.Delay(interval, stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }

    /// <summary>One poll tick. Returns (evaluated, failed) for the batch, or
    /// null when skipped because the previous tick is still running. Public so
    /// reliability tests can drive ticks deterministically.</summary>
    public async Task<(int Succeeded, int Failed)?> RunTickAsync(CancellationToken ct)
    {
        if (!MonitorTickGate.TryEnter(MonitorName, out var lease))
        {
            logger.LogWarning("{Monitor} tick skipped: previous tick still running (no overlap).", MonitorName);
            MonitorHeartbeat.RecordSkippedOverlapping(MonitorName);
            return null;
        }
        using (lease)
        {
            MonitorHeartbeat.RecordStart(MonitorName);
            var sw = Stopwatch.StartNew();
            try
            {
                using var scope = scopes.CreateScope();
                MonitorTenantGuard.WarnIfAmbientTenantLeaks(scope.ServiceProvider, MonitorName, logger);
                var store = scope.ServiceProvider.GetRequiredService<ICaseTrackingMonitorStore>();
                var tracking = scope.ServiceProvider.GetRequiredService<CaseTrackingService>();
                var cases = await store.ListActiveWithDueDateAsync(BatchCap, ct);
                var (succeeded, failed) = await MonitorBatch.ForEachIsolatedAsync(
                    MonitorName,
                    cases,
                    (item, itemCt) => tracking.EvaluateDelayNotificationsAsync(item.OrgId, item.CaseId, itemCt),
                    item => $"case {item.CaseId:N} (org {item.OrgId:N})",
                    logger,
                    ct);
                sw.Stop();
                if (failed > 0)
                {
                    MonitorHeartbeat.RecordFailure(MonitorName);
                    logger.LogWarning(
                        "{Monitor} tick finished with {Failed} failed item(s), {Succeeded} succeeded, " +
                        "{Listed} listed in {DurationMs}ms; failures retry next interval.",
                        MonitorName, failed, succeeded, cases.Count, sw.ElapsedMilliseconds);
                }
                else
                {
                    MonitorHeartbeat.RecordSuccess(MonitorName, sw.Elapsed);
                    logger.LogDebug("{Monitor} tick evaluated {Succeeded} case(s) of {Listed} listed in {DurationMs}ms.",
                        MonitorName, succeeded, cases.Count, sw.ElapsedMilliseconds);
                }
                return (succeeded, failed);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                sw.Stop();
                MonitorHeartbeat.RecordFailure(MonitorName);
                logger.LogError(ex, "{Monitor} batch failed after {DurationMs}ms; next interval retries.",
                    MonitorName, sw.ElapsedMilliseconds);
                return (0, 0);
            }
        }
    }
}
