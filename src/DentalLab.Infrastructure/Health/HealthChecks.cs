// M03: readiness probes live in Infrastructure (they need EF + store options).
// Api only maps them to /health/* endpoints — it never references EntityFramework.

using DentalLab.Domain.Common;
using DentalLab.Infrastructure.Files;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace DentalLab.Infrastructure.Health;

public sealed class SqlHealthCheck(OperationsDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            return await db.Database.CanConnectAsync(cancellationToken)
                ? HealthCheckResult.Healthy("SQL Server reachable.")
                : HealthCheckResult.Unhealthy("SQL Server connection failed.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("SQL Server probe threw.", ex);
        }
    }
}

public sealed class FileStoreHealthCheck(IOptions<FileStorageOptions> options, IClock clock) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var root = Path.GetFullPath(options.Value.RootPath, AppContext.BaseDirectory);
            Directory.CreateDirectory(root);
            var probe = Path.Combine(root, ".health-probe");
            File.WriteAllText(probe, clock.UtcNow.ToString("O"));
            File.Delete(probe);
            return Task.FromResult(HealthCheckResult.Healthy($"File store root writable: {root}."));
        }
        catch (Exception ex)
        {
            return Task.FromResult(HealthCheckResult.Unhealthy("File store root is not writable.", ex));
        }
    }
}

public sealed class OutboxLagHealthCheck(
    OperationsDbContext db, IOptions<HealthOptions> health, IClock clock) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var cutoff = clock.UtcNow.AddMinutes(-health.Value.OutboxOverdueMinutes);
            var overdue = await db.OutboxMessages
                .IgnoreQueryFilters()
                .CountAsync(m => !m.IsDeadLetter && m.DispatchedAtUtc == null && m.CreatedAtUtc < cutoff,
                    cancellationToken);
            return overdue > health.Value.MaxOverdueOutboxMessages
                ? HealthCheckResult.Degraded($"Outbox lag: {overdue} messages overdue.")
                : HealthCheckResult.Healthy($"Outbox lag nominal ({overdue} overdue).");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Outbox lag probe threw.", ex);
        }
    }
}
