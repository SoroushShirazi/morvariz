// Feature 46: durable webhook delivery worker. Polls due deliveries and lets
// the shared DeliveryService path (claim → dispatch → attempt history)
// do the work. Disabled by default; enable explicitly per environment.

using DentalLab.Application.Integration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DentalLab.Infrastructure.Integration.Dispatch;

public sealed class WebhookDeliveryWorker(
    IServiceScopeFactory scopes,
    IOptions<PartnerWebhookOptions> options,
    IConfiguration configuration,
    ILogger<WebhookDeliveryWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var enabled = configuration.GetValue<bool?>("PartnerWebhooks:WorkerEnabled")
            ?? options.Value.WorkerEnabled;
        if (!enabled)
        {
            logger.LogInformation("Webhook delivery worker is disabled by configuration.");
            return;
        }
        var configured = configuration.GetValue("PartnerWebhooks:IntervalSeconds", options.Value.IntervalSeconds);
        var interval = TimeSpan.FromSeconds(Math.Clamp(configured, 30, 3600));
        // Jitter the poll cadence so restarts do not thunder.
        var jitter = new Random();
        try { await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken); }
        catch (OperationCanceledException) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var sp = scope.ServiceProvider;
                var deliveries = sp.GetRequiredService<DeliveryService>();
                var processed = await deliveries.ProcessDueGlobalAsync(100, stoppingToken);
                if (processed.IsSuccess && processed.Value > 0)
                    logger.LogInformation("Webhook worker processed {Count} due deliveries.", processed.Value);

                var activity = sp.GetRequiredService<IntegrationActivityService>();
                var pruned = await activity.PruneAsync(
                    TimeSpan.FromDays(Math.Max(1, sp.GetRequiredService<IOptions<PartnerWebhookOptions>>().Value.ActivityRetentionDays)),
                    5000, stoppingToken);
                if (pruned > 0)
                    logger.LogInformation("Webhook worker pruned {Count} expired integration activities.", pruned);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                logger.LogError(ex, "Webhook delivery worker batch failed.");
            }

            var delay = interval + TimeSpan.FromSeconds(jitter.Next(0, (int)Math.Min(60, interval.TotalSeconds / 5 + 1)));
            try { await Task.Delay(delay, stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }
}
