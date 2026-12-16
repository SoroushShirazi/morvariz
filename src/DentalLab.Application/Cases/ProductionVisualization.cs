// CAD/CAM production visualization: read-only composition over the existing
// manufacturing traveler, design handoffs, case assets, equipment/workcells,
// inventory movements and quality records. No new domain state, no writes, no
// schema change. Derived labels/blockers are presentation only; every value is
// projected from an authoritative row and every section is permission-scoped.

using DentalLab.Application.Identity;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Cases;

public sealed record ProductionVisualizationOverview(
    int Total, int Open, int InProgress, int Blocked, int Completed, int Cancelled, int ReworkActive);

public sealed record ProductionVisualizationScope(
    bool Cases, bool Assets, bool Quality, bool Inventory, bool Equipment,
    Guid? BranchId = null);

public sealed record ProductionVisualizationQuery(
    string? Search, string? Status, string? Kind, string? Priority,
    Guid? AssignedTo, Guid? WorkcellId, Guid? EquipmentId, string Sort,
    int Page, int PageSize);

public sealed record ProductionDesignReference(
    Guid HandoffId, Guid AssetId, string? FileName, string? ContentType,
    int AssetVersion, int? SourceRevisionNumber, string Status,
    DateTimeOffset CreatedAtUtc, bool IsStale, int LatestCaseAssetVersion);

public sealed record ProductionOperationSummary(
    int Total, int Pending, int InProgress, int Done, int Skipped,
    string? CurrentType, DateTimeOffset? LastActivityAtUtc);

public sealed record ProductionQualitySummary(
    int Inspections, string? LatestVerdict, DateTimeOffset? LatestAtUtc,
    int Failures, int ActiveHolds);

public sealed record ProductionMaterialSummary(
    int Movements, string? LastItemName, string? LastLot, DateTimeOffset? LastAtUtc);

public sealed record ProductionBlocker(
    string Code, string Severity, string? Detail,
    string? RecordKind, Guid? RecordId, string Href);

public sealed record ProductionJobSummary(
    Guid TaskId, Guid CaseId,
    string? CaseNumber, string? CaseStatus, string? CasePriority,
    string Title, string Kind, string Status, string TaskPriority,
    Guid? AssignedMembershipId, string? AssignedTo, DateOnly? DueDate,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? StartedAtUtc,
    DateTimeOffset? CompletedAtUtc, string? StatusNote,
    int LineCount, string? RestorationSummary, string? Teeth,
    ProductionDesignReference? DesignReference,
    ProductionOperationSummary Operations,
    Guid? EquipmentId, string? EquipmentName, string? EquipmentStatus,
    Guid? WorkcellId, string? WorkcellName,
    ProductionQualitySummary? Quality, ProductionMaterialSummary? Materials,
    IReadOnlyList<ProductionBlocker> Blockers,
    DateTimeOffset LastActivityAtUtc, bool WritesBlocked);

public sealed record ProductionVisualizationPage(
    ProductionVisualizationOverview Overview,
    IReadOnlyList<ProductionJobSummary> Items,
    int Total, int Page, int PageSize,
    DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<string> Unavailable);

public sealed record ProductionCaseLine(
    Guid CaseLineId, string Tooth, string Shade, string? Material,
    int Quantity, string? ItemName, string? UnitRole);

public sealed record ProductionOperationRow(
    Guid OperationId, string Type, string Status,
    Guid? EquipmentId, string? EquipmentName,
    Guid? OperatorMembershipId, string? OperatorName,
    DateTimeOffset? StartedAtUtc, DateTimeOffset? CompletedAtUtc,
    string? Outcome, Guid? MovementId, DateTimeOffset CreatedAtUtc);

public sealed record ProductionAssetRow(
    Guid AssetId, string FileName, string ContentType, long SizeBytes,
    string Sha256, int Version, string? Role,
    Guid UploadedByMembershipId, string? UploadedBy,
    DateTimeOffset CreatedAtUtc, bool IsManufacturingSource);

public sealed record ProductionInspectionRow(
    Guid InspectionId, string Verdict, Guid? TaskId, string? Reason,
    Guid InspectorMembershipId, string? InspectorName, DateTimeOffset CreatedAtUtc);

public sealed record ProductionHoldRow(
    Guid HoldId, string ScopeKind, Guid ScopeId, string Reason,
    DateTimeOffset CreatedAtUtc);

public sealed record ProductionMaterialRow(
    Guid MovementId, Guid ItemId, string Sku, string ItemName, string Unit,
    decimal Quantity, string Type, string? Lot, DateOnly? ExpiryDate,
    Guid? TaskId, DateTimeOffset CreatedAtUtc);

public sealed record ProductionTimelineRow(
    string Kind, string Action, Guid? ActorMembershipId, string? ActorName,
    string? Detail, DateTimeOffset AtUtc);

public sealed record ProductionJobDetail(
    ProductionJobSummary Summary,
    string? PatientRef, string? ClinicName,
    IReadOnlyList<ProductionCaseLine> Lines,
    IReadOnlyList<ProductionOperationRow> Operations,
    IReadOnlyList<ProductionDesignReference> Handoffs,
    IReadOnlyList<ProductionAssetRow> Assets,
    IReadOnlyList<ProductionInspectionRow> Inspections,
    IReadOnlyList<ProductionHoldRow> Holds,
    IReadOnlyList<ProductionMaterialRow> Materials,
    IReadOnlyList<ProductionTimelineRow> Timeline,
    IReadOnlyList<string> Unavailable);

/// <summary>Infrastructure seam for the composed read model. Implementations
/// must apply OrgId explicitly (tenant isolation) and must not mutate state.</summary>
public interface IProductionVisualizationStore
{
    Task<ProductionVisualizationOverview> GetOverviewAsync(
        Guid orgId, Guid? branchId = null, CancellationToken ct = default);
    Task<(IReadOnlyList<ProductionJobSummary> Items, int Total)> ListJobsAsync(
        Guid orgId, ProductionVisualizationScope scope, ProductionVisualizationQuery query,
        CancellationToken ct = default);
    Task<ProductionJobDetail?> GetJobAsync(
        Guid orgId, Guid taskId, ProductionVisualizationScope scope,
        CancellationToken ct = default);
}

public sealed class ProductionVisualizationService(IProductionVisualizationStore store)
{
    private const int MaxPageSize = 100;

    private static ProductionVisualizationScope ScopeOf(MembershipContext ctx) => new(
        Cases: ctx.Has("cases.read"),
        Assets: ctx.Has("assets.read"),
        Quality: ctx.Has("quality.read"),
        Inventory: ctx.Has("inventory.read"),
        Equipment: ctx.Has("equipment.read"),
        BranchId: ctx.BranchId);

    private static IReadOnlyList<string> UnavailableOf(ProductionVisualizationScope s)
    {
        var list = new List<string>();
        if (!s.Cases) list.Add("cases");
        if (!s.Assets) list.Add("assets");
        if (!s.Quality) list.Add("quality");
        if (!s.Inventory) list.Add("inventory");
        if (!s.Equipment) list.Add("equipment");
        return list;
    }

    public async Task<Result<ProductionVisualizationPage>> ListAsync(
        MembershipContext ctx, Guid orgId, string? search, string? status, string? kind,
        string? priority, Guid? assignedTo, Guid? workcellId, Guid? equipmentId,
        string? sort, int page, int pageSize, CancellationToken ct = default)
    {
        if (ctx.OrgId != orgId) return Result<ProductionVisualizationPage>.Fail(Errors.Forbidden());
        if (!ctx.Has("tasks.read")) return Result<ProductionVisualizationPage>.Fail(Errors.Forbidden());

        if (status is not null && !Enum.TryParse<ProductionTaskStatus>(status, ignoreCase: true, out _))
            return Result<ProductionVisualizationPage>.Fail(Errors.Validation("Unknown production status filter."));
        if (kind is not null && !Enum.TryParse<ProductionTaskKind>(kind, ignoreCase: true, out _))
            return Result<ProductionVisualizationPage>.Fail(Errors.Validation("Unknown production kind filter."));
        if (priority is not null && !Enum.TryParse<ProductionTaskPriority>(priority, ignoreCase: true, out _))
            return Result<ProductionVisualizationPage>.Fail(Errors.Validation("Unknown production priority filter."));
        var sortKey = string.IsNullOrWhiteSpace(sort) ? "status" : sort.Trim().ToLowerInvariant();
        if (sortKey is not ("status" or "due" or "created" or "priority" or "title"))
            return Result<ProductionVisualizationPage>.Fail(Errors.Validation(
                "Sort must be status, due, created, priority, or title."));

        search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        if (search is { Length: > 120 })
            return Result<ProductionVisualizationPage>.Fail(Errors.Validation("Search is limited to 120 characters."));
        page = page <= 0 ? 1 : page;
        pageSize = pageSize is < 1 or > MaxPageSize ? 25 : pageSize;

        var scope = ScopeOf(ctx);
        var query = new ProductionVisualizationQuery(
            search, status, kind, priority, assignedTo, workcellId, equipmentId,
            sortKey, page, pageSize);
        var jobs = await store.ListJobsAsync(orgId, scope, query, ct);
        var overview = await store.GetOverviewAsync(orgId, scope.BranchId, ct);
        return Result<ProductionVisualizationPage>.Ok(new ProductionVisualizationPage(
            overview, jobs.Items, jobs.Total, page, pageSize,
            DateTimeOffset.UtcNow, UnavailableOf(scope)));
    }

    public async Task<Result<ProductionJobDetail>> GetAsync(
        MembershipContext ctx, Guid orgId, Guid taskId, CancellationToken ct = default)
    {
        if (ctx.OrgId != orgId) return Result<ProductionJobDetail>.Fail(Errors.Forbidden());
        if (!ctx.Has("tasks.read")) return Result<ProductionJobDetail>.Fail(Errors.Forbidden());
        var scope = ScopeOf(ctx);
        var detail = await store.GetJobAsync(orgId, taskId, scope, ct);
        return detail is null
            ? Result<ProductionJobDetail>.Fail(Errors.NotFound("production job", taskId.ToString()))
            : Result<ProductionJobDetail>.Ok(detail with { Unavailable = UnavailableOf(scope) });
    }
}
