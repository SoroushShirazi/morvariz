// Feature 45: subscription lifecycle worker. Calendar passage is not a domain
// event, so this monitor advances trial/period/grace/cancellation states and
// applies approved period-end plan changes. Every transition appends a
// revision; repeated passes are idempotent because dates/states advance.

using DentalLab.Application.Saas;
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
            try
            {
                using var scope = scopes.CreateScope();
                var billing = scope.ServiceProvider.GetRequiredService<SaasBillingService>();
                var planChanges = scope.ServiceProvider.GetRequiredService<SaasPlanChangeService>();
                // Plan changes run before renewal advancement so an approved
                // period-end change is applied instead of renewing the old plan.
                var applied = await planChanges.ApplyDueAsync(100, stoppingToken);
                var advanced = await billing.ProcessDueAsync(200, stoppingToken);
                if (advanced > 0 || applied > 0)
                    logger.LogInformation(
                        "SaaS monitor advanced {Advanced} subscriptions and applied {Applied} plan changes.",
                        advanced, applied);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                logger.LogError(ex, "SaaS billing monitor batch failed.");
            }

            try { await Task.Delay(interval, stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }
}
