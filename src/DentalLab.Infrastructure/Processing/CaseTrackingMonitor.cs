// Feature 37: bounded delay monitor. There is no scheduling/outbox event today
// for calendar passage, so this worker evaluates only active cases that carry
// an authoritative due date and asks the tracking service to materialize an
// idempotent delay notification. It never changes Case, task, quality or
// shipment state. Disabled in focused test hosts via Tracking:MonitorEnabled.

using DentalLab.Application.Portal;
using DentalLab.Application.Portal.Ports;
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
            try
            {
                using var scope = scopes.CreateScope();
                var store = scope.ServiceProvider.GetRequiredService<ICaseTrackingMonitorStore>();
                var tracking = scope.ServiceProvider.GetRequiredService<CaseTrackingService>();
                var cases = await store.ListActiveWithDueDateAsync(200, stoppingToken);
                foreach (var item in cases)
                {
                    stoppingToken.ThrowIfCancellationRequested();
                    try
                    {
                        await tracking.EvaluateDelayNotificationsAsync(
                            item.OrgId, item.CaseId, stoppingToken);
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(ex,
                            "Case tracking delay evaluation failed for case {CaseId}.",
                            item.CaseId);
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                logger.LogError(ex, "Case tracking delay monitor batch failed.");
            }

            try { await Task.Delay(interval, stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }
}
