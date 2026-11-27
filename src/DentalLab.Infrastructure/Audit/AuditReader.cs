// M04: audit read implementation. Explicit TenantId scoping (IgnoreQueryFilters +
// Where) like every sibling store: correct regardless of ambient scope, and
// cross-org reads are structurally impossible here (callers can only pass the
// orgId their own membership authorizes; the endpoint re-checks the path id).

using DentalLab.Application.Audit;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Audit;

public sealed class EfAuditReader(OperationsDbContext db) : IAuditReader
{
    public async Task<AuditPage> QueryAsync(
        Guid orgId, string? action, DateTimeOffset? from, DateTimeOffset? to,
        int page, int pageSize, CancellationToken ct = default,
        string? actor = null, string? resourceKind = null, string? resourceId = null)
    {
        var query = db.AuditEvents.IgnoreQueryFilters()
            .Where(a => a.TenantId == orgId)
            .OrderByDescending(a => a.OccurredAtUtc)
            .AsQueryable();
        if (!string.IsNullOrWhiteSpace(action)) query = query.Where(a => a.Action == action);
        if (from.HasValue) query = query.Where(a => a.OccurredAtUtc >= from.Value);
        if (to.HasValue) query = query.Where(a => a.OccurredAtUtc <= to.Value);
        if (!string.IsNullOrWhiteSpace(actor))
            query = query.Where(a => a.ActorId == actor || a.ActorKind == actor);
        if (!string.IsNullOrWhiteSpace(resourceKind)) query = query.Where(a => a.ResourceKind == resourceKind);
        if (!string.IsNullOrWhiteSpace(resourceId)) query = query.Where(a => a.ResourceId == resourceId);

        var total = await query.CountAsync(ct);
        var items = await query
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(a => new AuditEntry(a.Id, a.TenantId, a.ActorKind, a.ActorId, a.Action,
                a.ResourceKind, a.ResourceId, a.Outcome, a.Detail, a.Reason,
                a.CorrelationId, a.OccurredAtUtc))
            .ToListAsync(ct);
        return new AuditPage(items, total, pageSize);
    }

    public async Task<AuditPage> QueryByActorAsync(
        string actorId, int page, int pageSize, CancellationToken ct = default)
    {
        page = page <= 0 ? 1 : page;
        pageSize = pageSize is < 1 or > 100 ? 25 : pageSize;
        var query = db.AuditEvents.IgnoreQueryFilters()
            .Where(a => a.ActorId == actorId)
            .OrderByDescending(a => a.OccurredAtUtc)
            .AsQueryable();
        var total = await query.CountAsync(ct);
        var items = await query
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(a => new AuditEntry(a.Id, a.TenantId, a.ActorKind, a.ActorId, a.Action,
                a.ResourceKind, a.ResourceId, a.Outcome, a.Detail, a.Reason,
                a.CorrelationId, a.OccurredAtUtc))
            .ToListAsync(ct);
        return new AuditPage(items, total, pageSize);
    }
}
