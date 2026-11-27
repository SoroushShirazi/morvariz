// Feature 46: redacted integration activity. Security/operational events only —
// never secrets, headers, payloads, or patient data. Reads are org-pinned;
// retention is enforced by the worker pass.

using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Integration.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Integration;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.Application.Integration;

public sealed record IntegrationActivityDetails(
    Guid ActivityId, Guid? PartnerId, string Kind, string? Endpoint, string? Method,
    string Outcome, int? HttpStatus, long? DurationMs, string? ErrorCategory,
    string? CorrelationId, DateTimeOffset CreatedAtUtc);

public sealed record IntegrationActivityQuery(
    Guid? PartnerId, string? Kind, string? Outcome,
    DateTimeOffset? FromUtc, DateTimeOffset? ToUtc, int Cap);

public sealed class IntegrationActivityService(
    IIntegrationActivityStore activities,
    IUnitOfWork uow,
    IClock clock)
{
    /// <summary>Best-effort write in its own scope so logging can never break
    /// or join the caller's transaction.</summary>
    public async Task LogAsync(
        Guid orgId, Guid? partnerId, string kind, string? endpoint, string? method,
        string outcome, int? httpStatus, long? durationMs, string? errorCategory,
        string? correlationId, CancellationToken ct = default)
    {
        try
        {
            await activities.AddAsync(new IntegrationActivity
            {
                ActivityId = Guid.NewGuid(),
                OrgId = orgId,
                PartnerId = partnerId,
                Kind = kind,
                Endpoint = endpoint is { Length: > 200 } ? endpoint[..200] : endpoint,
                Method = method,
                Outcome = outcome,
                HttpStatus = httpStatus,
                DurationMs = durationMs,
                ErrorCategory = errorCategory,
                CorrelationId = correlationId,
                CreatedAtUtc = clock.UtcNow
            }, ct);
            await uow.SaveChangesAsync(ct);
        }
        catch (Exception) { /* diagnostics must never break traffic */ }
    }

    public static async Task LogAsync(
        IServiceProvider services, Guid orgId, Guid? partnerId, string kind,
        string? endpoint, string? method, string outcome, int? httpStatus,
        long? durationMs, string? errorCategory, string? correlationId,
        CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<IntegrationActivityService>();
        await svc.LogAsync(orgId, partnerId, kind, endpoint, method, outcome,
            httpStatus, durationMs, errorCategory, correlationId, ct);
    }

    public async Task<Result<IReadOnlyList<IntegrationActivityDetails>>> SearchAsync(
        MembershipContext ctx, IntegrationActivityQuery query, CancellationToken ct = default)
    {
        if (!ctx.Has("partners.read") && !ctx.Has("webhooks.manage"))
            return Result<IReadOnlyList<IntegrationActivityDetails>>.Fail(Errors.Forbidden());
        var rows = await activities.SearchAsync(ctx.OrgId, query.PartnerId, query.Kind, query.Outcome,
            query.FromUtc, query.ToUtc, Math.Clamp(query.Cap, 1, 500), ct);
        return Result<IReadOnlyList<IntegrationActivityDetails>>.Ok(rows.Select(a => new IntegrationActivityDetails(
            a.ActivityId, a.PartnerId, a.Kind, a.Endpoint, a.Method, a.Outcome, a.HttpStatus,
            a.DurationMs, a.ErrorCategory, a.CorrelationId, a.CreatedAtUtc)).ToList());
    }

    public async Task<int> PruneAsync(TimeSpan retention, int cap, CancellationToken ct = default) =>
        await activities.PruneOlderThanAsync(clock.UtcNow - retention, cap, ct);
}
