// MP26: bounded, org-pinned quality analytics read model. No query crosses a
// tenant boundary; every cap is explicit in the report.

using DentalLab.Application.QualityIntelligence.Ports;
using DentalLab.Domain.Inventory;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.QualityIntelligence;

public sealed class EfQualityAnalyticsStore(OperationsDbContext db) : IQualityAnalyticsStore
{
    private const int InspectionCap = 5000;
    private const int ObservationCap = 10000;
    private const int NcrCap = 5000;
    private const int TaskCap = 5000;
    private const int OperationCap = 5000;
    private const int CaseCap = 5000;
    private const int MovementCap = 5000;
    private const int InvestigationCap = 2000;
    private const int ActionCap = 2000;
    private const int HoldCap = 2000;
    private const int TemplateCap = 500;
    private const int RevisionCap = 1000;
    private const int ItemCap = 2000;

    public async Task<QualityAnalyticsRawData> LoadAsync(
        Guid orgId, DateTimeOffset since, CancellationToken ct = default)
    {
        var inspections = await db.QualityInspections.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.OrgId == orgId && i.CreatedAtUtc >= since)
            .OrderByDescending(i => i.CreatedAtUtc).Take(InspectionCap).ToListAsync(ct);
        var inspectionIds = inspections.Select(i => i.InspectionId).ToHashSet();

        var observations = await db.InspectionObservations.IgnoreQueryFilters().AsNoTracking()
            .Where(o => o.OrgId == orgId
                && (inspectionIds.Contains(o.InspectionId) || o.CreatedAtUtc >= since))
            .OrderByDescending(o => o.CreatedAtUtc).Take(ObservationCap).ToListAsync(ct);
        var ncrs = await db.Nonconformances.IgnoreQueryFilters().AsNoTracking()
            .Where(n => n.OrgId == orgId && n.CreatedAtUtc >= since)
            .OrderByDescending(n => n.CreatedAtUtc).Take(NcrCap).ToListAsync(ct);

        var taskIds = inspections.Where(i => i.TaskId.HasValue).Select(i => i.TaskId!.Value)
            .Concat(ncrs.Where(n => n.TaskId.HasValue).Select(n => n.TaskId!.Value))
            .Concat(ncrs.Where(n => n.ReworkTaskId.HasValue).Select(n => n.ReworkTaskId!.Value))
            .ToHashSet();
        var tasks = await db.ProductionTasks.IgnoreQueryFilters().AsNoTracking()
            .Where(t => t.OrgId == orgId
                && (taskIds.Contains(t.TaskId) || t.CreatedAtUtc >= since
                    || (t.CompletedAtUtc != null && t.CompletedAtUtc >= since)
                    || t.Kind == DentalLab.Domain.Cases.ProductionTaskKind.Rework))
            .OrderByDescending(t => t.CreatedAtUtc).Take(TaskCap).ToListAsync(ct);
        var loadedTaskIds = tasks.Select(t => t.TaskId).ToHashSet();

        var operationIds = ncrs.Where(n => n.OperationId.HasValue)
            .Select(n => n.OperationId!.Value).ToHashSet();
        var operations = await db.ProductionOperations.IgnoreQueryFilters().AsNoTracking()
            .Where(o => o.OrgId == orgId
                && (operationIds.Contains(o.OperationId) || loadedTaskIds.Contains(o.TaskId)
                    || o.CreatedAtUtc >= since
                    || (o.CompletedAtUtc != null && o.CompletedAtUtc >= since)))
            .OrderByDescending(o => o.CreatedAtUtc).Take(OperationCap).ToListAsync(ct);

        var caseIds = inspections.Select(i => i.CaseId)
            .Concat(ncrs.Select(n => n.CaseId))
            .Concat(tasks.Select(t => t.CaseId)).ToHashSet();
        var cases = await db.Cases.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.OrgId == orgId && caseIds.Contains(c.CaseId))
            .OrderByDescending(c => c.CreatedAtUtc).Take(CaseCap).ToListAsync(ct);

        var movementIds = ncrs.Where(n => n.MaterialMovementId.HasValue)
            .Select(n => n.MaterialMovementId!.Value).ToHashSet();
        var movements = await db.StockMovements.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId
                && (movementIds.Contains(m.MovementId) || m.CreatedAtUtc >= since))
            .OrderByDescending(m => m.CreatedAtUtc).Take(MovementCap).ToListAsync(ct);
        var itemIds = movements.Select(m => m.ItemId).ToHashSet();
        var items = await db.InventoryItems.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.OrgId == orgId && itemIds.Contains(i.ItemId)).Take(ItemCap).ToListAsync(ct);

        var templateIds = inspections.Where(i => i.TemplateId.HasValue)
            .Select(i => i.TemplateId!.Value).ToHashSet();
        var templates = await db.QualityTemplates.IgnoreQueryFilters().AsNoTracking()
            .Where(t => t.OrgId == orgId && (templateIds.Contains(t.TemplateId)
                || t.Status == DentalLab.Domain.Quality.QualityTemplateStatus.Released))
            .OrderBy(t => t.Title).Take(TemplateCap).ToListAsync(ct);
        var revisions = await db.QualityTemplateRevisions.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId && (templateIds.Contains(r.TemplateId)
                || templates.Select(t => t.TemplateId).Contains(r.TemplateId)))
            .OrderBy(r => r.TemplateId).ThenBy(r => r.RevisionNumber)
            .Take(RevisionCap).ToListAsync(ct);

        var investigations = await db.QualityInvestigations.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.OrgId == orgId && (i.StartedAtUtc >= since
                || (i.ClosedAtUtc != null && i.ClosedAtUtc >= since)))
            .OrderByDescending(i => i.StartedAtUtc).Take(InvestigationCap).ToListAsync(ct);
        var actions = await db.CorrectiveActions.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.OrgId == orgId && (a.CreatedAtUtc >= since
                || (a.VerifiedAtUtc != null && a.VerifiedAtUtc >= since)
                || a.Status != DentalLab.Domain.Quality.CorrectiveActionStatus.Closed))
            .OrderByDescending(a => a.CreatedAtUtc).Take(ActionCap).ToListAsync(ct);
        var holds = await db.QualityHolds.IgnoreQueryFilters().AsNoTracking()
            .Where(h => h.OrgId == orgId && (h.CreatedAtUtc >= since
                || h.Status == DentalLab.Domain.Quality.QualityHoldStatus.Active))
            .OrderByDescending(h => h.CreatedAtUtc).Take(HoldCap).ToListAsync(ct);

        var equipment = await db.Equipment.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.OrgId == orgId).ToListAsync(ct);
        var workcells = await db.Workcells.IgnoreQueryFilters().AsNoTracking()
            .Where(w => w.OrgId == orgId).ToListAsync(ct);
        var links = await db.WorkcellEquipmentLinks.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.OrgId == orgId).ToListAsync(ct);

        return new QualityAnalyticsRawData(
            InspectionCap, inspections, observations, ncrs, investigations, actions,
            holds, tasks, operations, cases, templates, revisions, equipment,
            workcells, links, movements, items);
    }
}
