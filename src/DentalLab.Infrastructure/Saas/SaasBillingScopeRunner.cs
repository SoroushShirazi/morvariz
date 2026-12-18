// Implementation of ISaasBillingScopeRunner: the only place that creates a DI
// scope for billing webhooks. Application code stays free of scope creation.

using DentalLab.Application.Saas;
using DentalLab.Application.Saas.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Saas;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.Infrastructure.Saas;

public sealed class SaasBillingScopeRunner(IServiceScopeFactory scopes) : ISaasBillingScopeRunner
{
    public async Task<Result> RetryWebhookInFreshScopeAsync(
        string rawBody, string? signature, int contentionBudget, CancellationToken ct = default)
    {
        using var scope = scopes.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<SaasBillingService>();
        return await service.ProcessWebhookAsync(rawBody, signature, contentionBudget, ct);
    }

    public async Task PersistFailureInFreshScopeAsync(
        BillingWebhookEvent incoming, string rawBody, string? failureMessage, CancellationToken ct = default)
    {
        using var scope = scopes.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<SaasBillingService>();
        await service.PersistFailureAsync(incoming, rawBody, failureMessage, ct);
    }
}
