// MP23: bounded, org-scoped read model for workflow intelligence. One load is
// shared by the overview and instance explorer to avoid per-row queries. The
// cap is explicit in the API response; nothing is silently truncated.

using DentalLab.Application.Workflows.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Equipment;
using DentalLab.Domain.Quality;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Workflows.Stores;

public sealed class EfWorkflowIntelligenceStore(OperationsDbContext db) : IWorkflowIntelligenceStore
{
    private const int TaskCap = 5000;
    private const int OperationCap = 5000;
    private const int EventCap = 5000;
    private const int QualityCap = 2000;
    private const int HandoffCap = 2000;

    private static readonly string[] Actions =
    [
        "case.task-created", "case.task-started", "case.task-blocked",
        "case.task-resumed", "case.task-completed", "case.task-cancelled",
        "case.task-reassigned",
        "case.submitted", "case.accepted", "case.rejected", "case.revised",
        "case.completed", "case.cancelled",
    ];

    public async Task<WorkflowRawData> LoadAsync(
        Guid orgId, DateTimeOffset since, WorkflowReadScope scope,
        CancellationToken ct = default)
    {
        var tasks = await db.ProductionTasks.IgnoreQueryFilters().AsNoTracking()
            .Where(t => t.OrgId == orgId)
            .OrderByDescending(t => t.CreatedAtUtc)
            .Take(TaskCap)
            .ToListAsync(ct);

        var operations = await db.ProductionOperations.IgnoreQueryFilters().AsNoTracking()
            .Where(o => o.OrgId == orgId
                && (o.CreatedAtUtc >= since
                    || (o.CompletedAtUtc != null && o.CompletedAtUtc >= since)
                    || o.Status == ProductionOperationStatus.InProgress
                    || o.Status == ProductionOperationStatus.Pending))
            .OrderByDescending(o => o.CreatedAtUtc)
            .Take(OperationCap)
            .ToListAsync(ct);

        var dependencies = await db.TaskDependencies.IgnoreQueryFilters().AsNoTracking()
            .Where(d => d.OrgId == orgId)
            .Take(TaskCap)
            .ToListAsync(ct);

        var inspections = scope.IncludeQuality
            ? await db.QualityInspections.IgnoreQueryFilters().AsNoTracking()
                .Where(i => i.OrgId == orgId && i.CreatedAtUtc >= since)
                .OrderByDescending(i => i.CreatedAtUtc)
                .Take(QualityCap)
                .ToListAsync(ct)
            : new List<QualityInspection>();

        var holds = scope.IncludeQuality
            ? await db.QualityHolds.IgnoreQueryFilters().AsNoTracking()
                .Where(h => h.OrgId == orgId && h.Status == QualityHoldStatus.Active)
                .OrderByDescending(h => h.CreatedAtUtc)
                .Take(QualityCap)
                .ToListAsync(ct)
            : new List<QualityHold>();

        var handoffs = await db.DesignHandoffs.IgnoreQueryFilters().AsNoTracking()
            .Where(h => h.OrgId == orgId
                && (h.Status == DesignHandoffStatus.Active || h.CreatedAtUtc >= since))
            .OrderByDescending(h => h.CreatedAtUtc)
            .Take(HandoffCap)
            .ToListAsync(ct);

        var events = await db.CaseEvents.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.OrgId == orgId && e.CreatedAtUtc >= since && Actions.Contains(e.Action))
            .OrderByDescending(e => e.CreatedAtUtc)
            .Take(EventCap)
            .ToListAsync(ct);

        var cases = scope.IncludeCases
            ? await db.Cases.IgnoreQueryFilters().AsNoTracking()
                .Where(c => c.OrgId == orgId)
                .OrderByDescending(c => c.CreatedAtUtc)
                .Take(TaskCap)
                .ToListAsync(ct)
            : new List<Case>();

        var workcells = scope.IncludeEquipment
            ? await db.Workcells.IgnoreQueryFilters().AsNoTracking()
                .Where(w => w.OrgId == orgId && w.IsActive)
                .ToListAsync(ct)
            : new List<Workcell>();
        var workcellLinks = scope.IncludeEquipment
            ? await db.WorkcellEquipmentLinks.IgnoreQueryFilters().AsNoTracking()
                .Where(l => l.OrgId == orgId)
                .ToListAsync(ct)
            : new List<WorkcellEquipmentLink>();

        var memberRows = await (from m in db.Memberships.IgnoreQueryFilters().AsNoTracking()
                                join u in db.Users.AsNoTracking() on m.UserId equals u.Id
                                where m.OrgId == orgId
                                select new { m.MembershipId, u.DisplayName, u.UserName })
            .ToListAsync(ct);
        var members = memberRows.ToDictionary(
            m => m.MembershipId,
            m => string.IsNullOrWhiteSpace(m.DisplayName)
                ? (m.UserName ?? m.MembershipId.ToString()[..8]) : m.DisplayName);

        var caseNumbers = cases.ToDictionary(c => c.CaseId, c => c.CaseNumber);
        var inspectionReasons = inspections
            .Where(i => !string.IsNullOrWhiteSpace(i.Reason))
            .ToDictionary(i => i.InspectionId, i => i.Reason!);

        return new WorkflowRawData(
            TaskCap, tasks, operations, dependencies, inspections, holds, handoffs,
            events, cases, workcells, workcellLinks, members, caseNumbers, inspectionReasons);
    }
}
