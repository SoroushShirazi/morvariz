// M04: scoped audit reads (org auditors see their own org; pre-org Empty-tenant rows stay
// invisible to org reads by the global filter — documented platform-console gap, M21).

namespace DentalLab.Application.Audit;

public sealed record AuditEntry(
    Guid Id, Guid TenantId, string ActorKind, string ActorId, string Action,
    string ResourceKind, string ResourceId, string Outcome, string? Detail, string? Reason,
    Guid CorrelationId, DateTimeOffset OccurredAtUtc);

public sealed record AuditPage(IReadOnlyList<AuditEntry> Items, int Total, int PageSize);

public interface IAuditReader
{
    Task<AuditPage> QueryAsync(
        Guid orgId, string? action, DateTimeOffset? from, DateTimeOffset? to,
        int page, int pageSize, CancellationToken ct = default,
        string? actor = null, string? resourceKind = null, string? resourceId = null);

    /// <summary>Phase 11 Identity Center: my own security history across tenants.
    /// Actor is always the authenticated user (never client-supplied); rows from
    /// every tenant where I acted are mine to see. Capped page size.</summary>
    Task<AuditPage> QueryByActorAsync(
        string actorId, int page, int pageSize, CancellationToken ct = default);
}
