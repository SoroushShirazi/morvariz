// Phase 28: persistent schedule poller. Schedule due times live in the database,
// so restarting the API cannot lose a schedule.
//
// Reliability contract (see docs/engineering/monitors-reliability.md):
// - Single-flight: in-process ticks never overlap (MonitorTickGate). Cross-host
//   races are absorbed by the idempotency key: two hosts racing the same due
//   row compute the same execution key, the loser finds the existing execution
//   and runs nothing twice. Residual: both hosts may advance NextRunUtc, which
//   skips one occurrence instead of duplicating it (fail-safe direction).
// - Catch-up: gradual. A missed fire replays on the next poll and NextRunUtc
//   advances exactly one occurrence per AdvanceAsync, so a long outage drains
//   one fire per poll (forward-only, never a multi-fire burst in one tick).
// - Isolation: the whole batch is one RunDueSchedulesAsync call; per-schedule
//   isolation lives in that service (a poison schedule disables itself). A
//   batch-level throw is logged with duration and retried on the next poll.
// - Tenant: fan-out across orgs; runs scope-free with explicit OrgIds (M04
//   IgnoreQueryFilters + explicit-predicate convention). Never BeginScope here.
// - Shutdown: the poll delay and the service call both observe stoppingToken.

using System.Diagnostics;
using DentalLab.Application.Automation;
using DentalLab.Infrastructure.Health;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DentalLab.Infrastructure.Automation;

public sealed class AutomationSchedulerService(
    IServiceScopeFactory scopes,
    ILogger<AutomationSchedulerService> logger) : BackgroundService
{
    public const string MonitorName = "automation-scheduler";
    private static readonly TimeSpan Poll = TimeSpan.FromSeconds(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await RunTickAsync(stoppingToken);
            try { await Task.Delay(Poll, stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }

    /// <summary>One poll tick. Returns the number of due schedules run, or null
    /// when the tick was skipped because the previous tick is still running.
    /// Public so reliability tests can drive ticks deterministically.</summary>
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
                var runtime = scope.ServiceProvider.GetRequiredService<AutomationRuntimeService>();
                var ran = await runtime.RunDueSchedulesAsync(ct);
                sw.Stop();
                MonitorHeartbeat.RecordSuccess(MonitorName, sw.Elapsed);
                if (ran > 0)
                    logger.LogInformation("{Monitor} ran {Count} due schedule(s) in {DurationMs}ms.",
                        MonitorName, ran, sw.ElapsedMilliseconds);
                else
                    logger.LogDebug("{Monitor} tick found no due schedules ({DurationMs}ms).",
                        MonitorName, sw.ElapsedMilliseconds);
                return ran;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                sw.Stop();
                MonitorHeartbeat.RecordFailure(MonitorName);
                logger.LogError(ex, "{Monitor} batch failed after {DurationMs}ms; next poll retries.",
                    MonitorName, sw.ElapsedMilliseconds);
                return 0;
            }
        }
    }
}
