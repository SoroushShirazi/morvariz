// Feature 44: scheduled-report monitor. Calendar passage has no domain event,
// so this worker periodically asks ReportRunService to advance due schedules
// and enqueue one idempotent job per (schedule, due instant). It never executes
// a report inline and never changes report data. Disabled in focused test hosts
// via Analytics:SchedulerEnabled.

using DentalLab.Application.Analytics;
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
            try
            {
                using var scope = scopes.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<ReportRunService>();
                var enqueued = await service.EnqueueDueAsync(100, stoppingToken);
                if (enqueued > 0)
                    logger.LogInformation("Enqueued {Count} due scheduled reports.", enqueued);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                logger.LogError(ex, "Report schedule monitor batch failed.");
            }

            try { await Task.Delay(interval, stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }
}
