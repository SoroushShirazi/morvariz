// Phase 30: persistence and source-data seam for scheduling. Reads are
// tenant/branch scoped; plans are versioned; allocations belong to a version.

using DentalLab.Application.Scheduling;
using DentalLab.Domain.Scheduling;

namespace DentalLab.Application.Scheduling.Ports;

public sealed record SchedulingSourceSnapshot(
    IReadOnlyList<SchedulingTaskInput> Tasks,
    IReadOnlyList<SchedulingResource> Resources,
    IReadOnlyList<SchedulingDependency> Dependencies,
    IReadOnlyDictionary<Guid, string> BlockedCodes,
    IReadOnlyDictionary<Guid, (DateTimeOffset StartUtc, DateTimeOffset EndUtc, string WorkcellName)> Actuals,
    IReadOnlyDictionary<Guid, (string CaseNumber, string Title, string Status, string? DueDate)> TaskInfo);

public sealed record CurrentScheduleAllocation(
    ScheduleAllocation Allocation,
    Guid PlanId,
    string PlanName,
    string PlanStatus,
    Guid VersionId,
    int VersionNumber,
    string VersionStatus,
    DateTimeOffset? PublishedAtUtc);

public interface ISchedulingStore
{
    /// <summary>Phase 34: the current published allocation for one task, if any.
    /// Only a plan's current version is considered; superseded/draft versions
    /// are not execution facts. A branch filter restricts the owning plan to
    /// the caller's branch (plus org-wide plans); null reads every branch.</summary>
    Task<CurrentScheduleAllocation?> FindCurrentAllocationForTaskAsync(Guid orgId, Guid taskId,
        CancellationToken ct = default, Guid? branchId = null);

    Task<SchedulingSourceSnapshot> GetSnapshotAsync(
        Guid orgId, Guid? branchId, DateTimeOffset now, CancellationToken ct = default);

    Task<SchedulePlan?> GetPlanAsync(Guid orgId, Guid planId, CancellationToken ct = default);
    Task<List<SchedulePlan>> ListPlansAsync(Guid orgId, CancellationToken ct = default);
    Task AddPlanAsync(SchedulePlan plan, CancellationToken ct = default);
    Task UpdatePlanAsync(SchedulePlan plan, CancellationToken ct = default);

    Task<ScheduleVersion?> GetVersionAsync(Guid orgId, Guid versionId, CancellationToken ct = default);
    Task<ScheduleVersion?> GetCurrentVersionAsync(SchedulePlan plan, CancellationToken ct = default);
    /// <summary>Batch 100: current versions for many plans in one round trip
    /// (list path; keyed by PlanId). Replaces the per-plan N+1.</summary>
    Task<Dictionary<Guid, ScheduleVersion>> GetCurrentVersionsAsync(Guid orgId,
        IReadOnlyList<Guid> planIds, CancellationToken ct = default);
    Task<List<ScheduleVersion>> ListVersionsAsync(Guid orgId, Guid planId, CancellationToken ct = default);
    Task<int> NextVersionNumberAsync(Guid orgId, Guid planId, CancellationToken ct = default);
    Task AddVersionAsync(ScheduleVersion version, CancellationToken ct = default);
    Task UpdateVersionAsync(ScheduleVersion version, CancellationToken ct = default);

    Task<List<ScheduleAllocation>> ListAllocationsAsync(Guid orgId, Guid versionId, CancellationToken ct = default);
    Task AddAllocationAsync(ScheduleAllocation allocation, CancellationToken ct = default);
    Task RemoveAllocationsAsync(Guid orgId, Guid versionId, CancellationToken ct = default);
    /// <summary>Cross-plan double-booking guard: allocations on the same workcell
    /// overlapping [start, end) owned by other versions (any status).</summary>
    Task<List<ScheduleAllocation>> ListOverlappingAllocationsAsync(Guid orgId, Guid workcellId,
        DateTimeOffset start, DateTimeOffset end, Guid excludeVersionId, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
    // Feature 37: published allocations for one case (portal tracking timeline).
    // A branch filter restricts the owning plan to the caller's branch (plus
    // org-wide plans); null reads every branch.
    Task<List<PublishedCaseAllocation>> ListPublishedAllocationsForCaseAsync(
        Guid orgId, Guid caseId, CancellationToken ct = default, Guid? branchId = null);

    /// <summary>Current published allocations in scope (cross-plan overlap
    /// guard). Only each plan's current version counts; superseded/draft
    /// versions are not execution facts. A branch filter keeps the owning
    /// plan to the caller's branch plus org-wide plans; null reads all.</summary>
    Task<List<ScheduleAllocation>> ListPublishedAllocationsAsync(
        Guid orgId, Guid? branchId, Guid? excludeVersionId, CancellationToken ct = default);
}
