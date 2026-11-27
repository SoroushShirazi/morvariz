// Licensing: request-scoped effective-mode resolver with a 5-second memory cache.
// One source of truth: every decision comes from LicenseService → LicensePolicy.
// A failed resolution (database hiccup) does NOT fabricate a block — reads, export
// and sign-in stay reachable, matching the "never trap customer data" rule.

using System.Collections.Concurrent;
using DentalLab.Application.Licensing;
using DentalLab.Domain.Common;
using Microsoft.Extensions.Options;

namespace DentalLab.Api.Licensing;

public sealed class LicenseGuard(
    IServiceScopeFactory scopes,
    IClock clock,
    IOptions<LicensingOptions> options,
    ILogger<LicenseGuard> logger)
{
    /// <summary>Short enough that a renewal/revocation takes effect immediately in
    /// practice, long enough that a write burst costs one lookup.</summary>
    public static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(5);

    private readonly ConcurrentDictionary<Guid, (LicenseStatusView View, DateTimeOffset ExpiresAt)> _cache = new();

    public string DeviceId => LicenseDevice.Current(options.Value.DeviceId);

    public async Task<LicenseStatusView?> ResolveAsync(Guid orgId, CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        if (_cache.TryGetValue(orgId, out var cached) && cached.ExpiresAt > now) return cached.View;

        try
        {
            using var scope = scopes.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<LicenseService>();
            var outcome = await service.StatusAsync(orgId, DeviceId, ct);
            if (outcome.IsFailure)
            {
                logger.LogWarning("License status for org {OrgId} could not be resolved: {Error}.", orgId, outcome.Error);
                return null;
            }
            _cache[orgId] = (outcome.Value, now.Add(CacheTtl));
            return outcome.Value;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "License status for org {OrgId} could not be resolved.", orgId);
            return null;
        }
    }

    /// <summary>Drops the cached mode so an operator action is visible on the next request.</summary>
    public void Invalidate(Guid orgId) => _cache.TryRemove(orgId, out _);
}
