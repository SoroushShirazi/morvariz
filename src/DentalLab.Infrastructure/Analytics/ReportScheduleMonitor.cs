// Feature 44: scheduled-report monitor. Calendar passage has no domain event,
// so this worker periodically asks ReportRunService to advance due schedules
// and enqueue one idempotent job per (schedule, due instant). It never executes
// a report inline and never changes report data. Disabled in focused test hosts
// via Analytics:SchedulerEnabled.
//
// Reliability contract (see docs/engineering/monitors-reliability.md):
// - Single-flight: in-process ticks never overlap (MonitorTickGate). Cross-host
//   single-flight is owned by ReportRunService.EnqueueDueAsync (M133): each due
//   row is re-read before enqueue and the advance is guarded by a concurrency
//   token — the loser skips, so a (schedule, due instant) is enqueued once.
// - Catch-up (skip policy): a missed fire advances NextRunUtc to the next
//   occurrence from now; missed occurrences are NOT backfilled.
// - Isolation: EnqueueDueAsync isolates per schedule (failed enqueue or lost
//   race skips that row only). A batch-level throw is logged with duration and
//   retried on the next interval.
// - Tenant: fan-out across orgs; runs scope-free. The durable job carries the
//   tenant and ReportRunJobHandler opens an explicit scope before executing.
// - Shutdown: the initial/stagger delays and the service call observe
//   stoppingToken.

using System.Diagnostics;
using DentalLab.Application.Analytics;
using DentalLab.Infrastructure.Health;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DentalLab.Infrastructure.Analytics;

public sealed class ReportScheduleMonitor(
    IServiceScopeFactory scopes,
    IConfiguration configuration,
    ILogger<ReportScheduleMonitor> logger) : BackgroundService
{
    public const string MonitorName = "report-schedule";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue("Analytics:SchedulerEnabled", true))
        {
            logger.LogInformation("Report schedule monitor is disabled by configuration.");
            return;
        }
        var configured = configuration.GetValue("Analytics:SchedulerIntervalSeconds", 300);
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

    /// <summary>One poll tick. Returns the number of schedules enqueued, or
    /// null when skipped because the previous tick is still running. Public so
    /// reliability tests can drive ticks deterministically.</summary>
    public async Task<int?> RunTickAsync(CancellationToken ct)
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
                var service = scope.ServiceProvider.GetRequiredService<ReportRunService>();
                var enqueued = await service.EnqueueDueAsync(100, ct);
                sw.Stop();
                MonitorHeartbeat.RecordSuccess(MonitorName, sw.Elapsed);
                if (enqueued > 0)
                    logger.LogInformation("{Monitor} enqueued {Count} due scheduled report(s) in {DurationMs}ms.",
                        MonitorName, enqueued, sw.ElapsedMilliseconds);
                else
                    logger.LogDebug("{Monitor} tick enqueued nothing ({DurationMs}ms).",
                        MonitorName, sw.ElapsedMilliseconds);
                return enqueued;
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
                return 0;
            }
        }
    }
}
