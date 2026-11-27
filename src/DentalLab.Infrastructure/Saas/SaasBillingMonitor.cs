// Feature 45: subscription lifecycle worker. Calendar passage is not a domain
// event, so this monitor advances trial/period/grace/cancellation states and
// applies approved period-end plan changes. Every transition appends a
// revision; repeated passes are idempotent because dates/states advance.
//
// Reliability contract (see docs/engineering/monitors-reliability.md):
// - Single-flight: in-process ticks never overlap (MonitorTickGate). Cross-host
//   races are absorbed per subscription: renewals carry an externalRef/payment
//   idempotency check, and every transition advances stored state so a second
//   pass finds nothing due (at-least-once ticks, exactly-once effects).
// - Catch-up (collapse policy): a missed interval collapses into a single
//   transition on the next pass (trial->past-due, period->renewal/past-due).
//   No retroactive billing burst: renewals anchor on the stored period end.
// - Isolation: the two phases (plan changes, billing advancement) are isolated
//   from each other — a plan-change failure is logged and billing still runs.
//   Per-subscription isolation lives in SaasBillingService.ProcessDueAsync (a
//   poison subscription is skipped and retried next pass).
// - Tenant: fan-out across orgs; runs scope-free with row-owned OrgIds. Never
//   BeginScope here.
// - Shutdown: the stagger delay and both phases observe stoppingToken.

using System.Diagnostics;
using DentalLab.Application.Saas;
using DentalLab.Infrastructure.Health;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DentalLab.Infrastructure.Saas;

public sealed class SaasBillingMonitor(
    IServiceScopeFactory scopes,
    IConfiguration configuration,
    ILogger<SaasBillingMonitor> logger) : BackgroundService
{
    public const string MonitorName = "saas-billing";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue("Saas:Billing:MonitorEnabled", true))
        {
            logger.LogInformation("SaaS billing monitor is disabled by configuration.");
            return;
        }
        var configured = configuration.GetValue("Saas:Billing:MonitorIntervalSeconds", 300);
        var interval = TimeSpan.FromSeconds(Math.Clamp(configured, 30, 3600));
        try { await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken); }
        catch (OperationCanceledException) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            await RunTickAsync(stoppingToken);
            try { await Task.Delay(interval, stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }

    /// <summary>One poll tick. Returns (appliedPlanChanges, advancedSubscriptions),
    /// or null when skipped because the previous tick is still running. Public so
    /// reliability tests can drive ticks deterministically.</summary>
    public async Task<(int Applied, int Advanced)?> RunTickAsync(CancellationToken ct)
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
            var applied = 0;
            var advanced = 0;
            var phaseFailed = false;
            try
            {
                using var scope = scopes.CreateScope();
                MonitorTenantGuard.WarnIfAmbientTenantLeaks(scope.ServiceProvider, MonitorName, logger);
                var billing = scope.ServiceProvider.GetRequiredService<SaasBillingService>();
                var planChanges = scope.ServiceProvider.GetRequiredService<SaasPlanChangeService>();
                // Plan changes run before renewal advancement so an approved
                // period-end change is applied instead of renewing the old plan.
                // Phases are isolated: a plan-change failure must not block
                // billing advancement (and vice versa).
                try
                {
                    applied = await planChanges.ApplyDueAsync(100, ct);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    phaseFailed = true;
                    logger.LogError(ex, "{Monitor} plan-change phase failed; billing phase still runs.",
                        MonitorName);
                }
                try
                {
                    advanced = await billing.ProcessDueAsync(200, ct);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    phaseFailed = true;
                    logger.LogError(ex, "{Monitor} billing-advance phase failed after plan changes applied {Applied}.",
                        MonitorName, applied);
                }
                sw.Stop();
                if (phaseFailed)
                {
                    MonitorHeartbeat.RecordFailure(MonitorName);
                    logger.LogWarning(
                        "{Monitor} tick finished degraded in {DurationMs}ms (applied {Applied}, advanced {Advanced}); " +
                        "failed phases retry next interval.",
                        MonitorName, sw.ElapsedMilliseconds, applied, advanced);
                }
                else
                {
                    MonitorHeartbeat.RecordSuccess(MonitorName, sw.Elapsed);
                    if (advanced > 0 || applied > 0)
                        logger.LogInformation(
                            "{Monitor} advanced {Advanced} subscription(s) and applied {Applied} plan change(s) in {DurationMs}ms.",
                            MonitorName, advanced, applied, sw.ElapsedMilliseconds);
                    else
                        logger.LogDebug("{Monitor} tick found nothing due ({DurationMs}ms).",
                            MonitorName, sw.ElapsedMilliseconds);
                }
                return (applied, advanced);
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
                return (applied, advanced);
            }
        }
    }
}
