// Licensing: thin EF store and file adapter (rules live in LicenseService).
// License rows carry no global tenant query filter: the write guard and the operator
// plane must read a license for an explicit org, and every query filters by OrgId or
// LicenseId itself. Offline file verification is logged here — the service stays
// free of logging and treats an invalid file as "ignore and keep the online state".

using DentalLab.Application.Licensing;
using DentalLab.Domain.Licensing;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using DentalLab.Application.Licensing.Ports;

namespace DentalLab.Infrastructure.Licensing;

public sealed class EfLicenseStore(OperationsDbContext db) : ILicenseStore
{
    public Task<License?> GetAsync(Guid licenseId, CancellationToken ct = default) =>
        db.Licenses.FirstOrDefaultAsync(l => l.LicenseId == licenseId, ct);

    public Task<List<License>> ListByOrgAsync(Guid orgId, CancellationToken ct = default) =>
        db.Licenses.AsNoTracking()
            .Where(l => l.OrgId == orgId)
            .OrderByDescending(l => l.IssuedAtUtc)
            .ToListAsync(ct);

    public Task<List<License>> ListAsync(Guid? orgId, int cap, CancellationToken ct = default)
    {
        var query = db.Licenses.AsNoTracking();
        if (orgId is { } scope && scope != Guid.Empty) query = query.Where(l => l.OrgId == scope);
        return query
            .OrderByDescending(l => l.IssuedAtUtc)
            .Take(Math.Clamp(cap, 1, 1000))
            .ToListAsync(ct);
    }

    public Task AddAsync(License row, CancellationToken ct = default)
    {
        db.Licenses.Add(row);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(License row, CancellationToken ct = default)
    {
        var tracked = db.ChangeTracker.Entries<License>()
            .FirstOrDefault(e => e.Entity.LicenseId == row.LicenseId);
        if (tracked is not null) db.Entry(tracked.Entity).CurrentValues.SetValues(row);
        else if (db.Entry(row).State == EntityState.Detached) db.Licenses.Update(row);
        return Task.CompletedTask;
    }
}

public sealed class LicenseFileSource(
    IOptions<LicensingOptions> options,
    ILogger<LicenseFileSource> logger) : ILicenseFileSource
{
    public LicenseFileRead Read()
    {
        var settings = options.Value;
        var path = settings.ResolveFilePath();
        if (!File.Exists(path)) return new LicenseFileRead(false, null, null);

        string json;
        try
        {
            json = File.ReadAllText(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("License file {Path} could not be read: {Reason}. Ignored.", path, ex.Message);
            return new LicenseFileRead(false, null, "unreadable");
        }

        if (string.IsNullOrWhiteSpace(settings.PublicKey))
        {
            logger.LogWarning(
                "License file {Path} is present but Licensing:PublicKey is not configured. Ignored.", path);
            return new LicenseFileRead(false, null, "no-public-key");
        }

        if (!LicenseFile.TryVerify(json, settings.PublicKey, out var payload, out var error) || payload is null)
        {
            logger.LogWarning("License file {Path} was rejected: {Reason}. Ignored.", path, error);
            return new LicenseFileRead(false, null, error);
        }

        logger.LogInformation(
            "License file verified: license {LicenseId} org {OrgId} plan {PlanCode} expires {ExpiresAt}.",
            payload.LicenseId, payload.OrgId, payload.PlanCode, LicenseFile.FormatUtc(payload.ExpiresAtUtc));
        return new LicenseFileRead(true, payload, null);
    }
}

/// <summary>Verifies morvariz.lic once at startup so a freshly installed offline
/// license is active before the first request, not only after the first status read.</summary>
public sealed class LicenseFileBootstrap(IServiceScopeFactory scopes, ILogger<LicenseFileBootstrap> logger)
    : Microsoft.Extensions.Hosting.IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<LicenseService>();
            var result = await service.ImportFileAsync(cancellationToken);
            if (result.IsFailure)
                logger.LogWarning("License file import at startup failed: {Error}.", result.Error);
        }
        catch (Exception ex)
        {
            // Licensing must never prevent the host from starting: reads and export stay
            // reachable even if the database or the file is unavailable right now.
            logger.LogWarning(ex, "License file import at startup was skipped.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
