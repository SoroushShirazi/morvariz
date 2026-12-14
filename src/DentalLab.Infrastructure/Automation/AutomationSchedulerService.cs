// Phase 28: persistent schedule poller. Schedule due times live in the database,
// so restarting the API cannot lose a schedule. The claim/advance happens before
// execution to prevent two workers from running the same occurrence.

using DentalLab.Application.Automation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DentalLab.Infrastructure.Automation;

public sealed class AutomationSchedulerService(
    IServiceScopeFactory scopes,
    ILogger<AutomationSchedulerService> logger) : BackgroundService
{
    private static readonly TimeSpan Poll = TimeSpan.FromSeconds(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var runtime = scope.ServiceProvider.GetRequiredService<AutomationRuntimeService>();
                var ran = await runtime.RunDueSchedulesAsync(stoppingToken);
                if (ran > 0) logger.LogInformation("Automation scheduler ran {Count} due schedule(s).", ran);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Automation scheduler batch failed.");
            }
            try { await Task.Delay(Poll, stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }
}
