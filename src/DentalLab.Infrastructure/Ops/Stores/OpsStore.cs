// G48: ops read-model implementation (thin EF wrapper; guards live in OpsService).
// Migration state comes from DatabaseFacade (applied + pending, no migrate call
// — health checks never mutate). Queue depths and failures are per-org counts
// over real rows (payloads never leave the database). Storage bytes come from
// DigitalAsset metadata (bytes live in IFileStore, never in SQL). Service info
// is real assembly/environment data; deployment flags are real config values
// (booleans only — paths and connection strings never leave the server).

using System.Reflection;
using System.Runtime.Versioning;
using DentalLab.Application.Ops.Ports;
using DentalLab.Domain.Common;
using DentalLab.Infrastructure.Files;
using DentalLab.Infrastructure.Health;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace DentalLab.Infrastructure.Ops.Stores;

public sealed class OpsStore(
    OperationsDbContext db,
    IOptions<FileStorageOptions> fileOptions,
    IOptions<HealthOptions> healthOptions,
    IConfiguration configuration,
    IClock clock) : IOpsStore
{
    public async Task<bool> CanConnectAsync(CancellationToken ct = default)
    {
        try { return await db.Database.CanConnectAsync(ct); }
        catch (Exception) { return false; }
    }

    public async Task<OpsMigrationState> GetMigrationStateAsync(CancellationToken ct = default)
    {
        try
        {
            var applied = await db.Database.GetAppliedMigrationsAsync(ct);
            var pending = await db.Database.GetPendingMigrationsAsync(ct);
            return new OpsMigrationState(applied.ToList(), pending.ToList());
        }
        catch (Exception)
        {
            return new OpsMigrationState([], []);
        }
    }

    public async Task<OpsQueueDepths> GetQueueDepthsAsync(Guid orgId, CancellationToken ct = default)
    {
        var cutoff = clock.UtcNow.AddMinutes(-healthOptions.Value.OutboxOverdueMinutes);
        var outboxPending = await db.OutboxMessages.IgnoreQueryFilters().AsNoTracking()
            .CountAsync(m => m.TenantId == orgId && !m.IsDeadLetter && m.DispatchedAtUtc == null, ct);
        var outboxOverdue = await db.OutboxMessages.IgnoreQueryFilters().AsNoTracking()
            .CountAsync(m => m.TenantId == orgId && !m.IsDeadLetter && m.DispatchedAtUtc == null
                && m.CreatedAtUtc < cutoff, ct);
        var outboxDead = await db.OutboxMessages.IgnoreQueryFilters().AsNoTracking()
            .CountAsync(m => m.TenantId == orgId && m.IsDeadLetter, ct);
        var jobsQueued = await db.JobQueueItems.IgnoreQueryFilters().AsNoTracking()
            .CountAsync(j => j.TenantId == orgId && j.State == JobState.Queued, ct);
        var jobsRunning = await db.JobQueueItems.IgnoreQueryFilters().AsNoTracking()
            .CountAsync(j => j.TenantId == orgId && j.State == JobState.Running, ct);
        var jobsDead = await db.JobQueueItems.IgnoreQueryFilters().AsNoTracking()
            .CountAsync(j => j.TenantId == orgId && j.State == JobState.DeadLetter, ct);
        return new OpsQueueDepths(outboxPending, outboxOverdue, outboxDead, jobsQueued, jobsRunning, jobsDead);
    }

    public async Task<OpsStorageState> GetStorageStateAsync(Guid orgId, CancellationToken ct = default)
    {
        var rows = await db.Set<DentalLab.Domain.Files.DigitalAsset>()
            .IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.OrgId == orgId && !a.IsDeleted)
            .Select(a => (long)a.SizeBytes)
            .ToListAsync(ct);
        long used = 0;
        foreach (var size in rows) used += size;
        return new OpsStorageState(fileOptions.Value.MaxBytes, used, rows.Count);
    }

    public async Task<IReadOnlyList<OpsFailure>> GetRecentFailuresAsync(Guid orgId, int take, CancellationToken ct = default)
    {
        take = take is < 1 or > 50 ? 20 : take;
        var failures = new List<OpsFailure>();

        var deadOutbox = await db.OutboxMessages.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.TenantId == orgId && m.IsDeadLetter)
            .OrderByDescending(m => m.CreatedAtUtc)
            .Take(take)
            .Select(m => new { m.EventName, m.EventId, m.LastError, m.CreatedAtUtc })
            .ToListAsync(ct);
        foreach (var m in deadOutbox)
            failures.Add(new OpsFailure("outbox-dead-letter",
                $"{m.EventName} {m.EventId}",
                Truncate(m.LastError ?? "Dispatch failed; see server logs for the correlation id."),
                m.CreatedAtUtc));

        var deadJobs = await db.JobQueueItems.IgnoreQueryFilters().AsNoTracking()
            .Where(j => j.TenantId == orgId && j.State == JobState.DeadLetter)
            .OrderByDescending(j => j.CreatedAtUtc)
            .Take(take)
            .Select(j => new { j.JobType, j.Id, j.LastError, j.CreatedAtUtc })
            .ToListAsync(ct);
        foreach (var j in deadJobs)
            failures.Add(new OpsFailure("job-dead-letter",
                $"{j.JobType} {j.Id}",
                Truncate(j.LastError ?? "Job failed; see server logs for the correlation id."),
                j.CreatedAtUtc));

        return failures
            .OrderByDescending(f => f.At)
            .Take(take)
            .ToList();
    }

    public Task<OpsServiceInfo> GetServiceInfoAsync(CancellationToken ct = default)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? assembly.GetName().Version?.ToString() ?? "unknown";
        var framework = Assembly.GetEntryAssembly()
            ?.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName ?? "unknown";
        // Same source as DependencyInjection environment detection: config first,
        // then the ASPNETCORE_ENVIRONMENT variable, defaulting to Production.
        var environment = configuration["ASPNETCORE_ENVIRONMENT"]
            ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            ?? "Production";
        return Task.FromResult(new OpsServiceInfo(
            "DentalLab.Api", version, environment, framework, clock.UtcNow));
    }

    public Task<OpsDeploymentInfo> GetDeploymentInfoAsync(CancellationToken ct = default)
    {
        var windowsService = configuration.GetValue("Hosting:WindowsService", false);
        var frontendPath = configuration.GetValue<string?>("Frontend:Path");
        var frontendConfigured = !string.IsNullOrWhiteSpace(frontendPath)
            && Directory.Exists(Path.GetFullPath(frontendPath, AppContext.BaseDirectory));
        return Task.FromResult(new OpsDeploymentInfo(windowsService, frontendConfigured));
    }

    private static string Truncate(string value) => value.Length > 500 ? value[..500] : value;
}
