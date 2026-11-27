// MP25: bounded, org-pinned read model for forecasting. No table scan crosses
// a tenant boundary, and every cap is explicit in the service result.

using DentalLab.Application.Forecasting.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Quality;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Forecasting;

public sealed class EfForecastDataStore(OperationsDbContext db) : IForecastDataStore
{
    private const int TaskCap = 5000;
    private const int OperationCap = 5000;
    private const int CaseCap = 5000;
    private const int InspectionCap = 2000;

    public async Task<ForecastRawData> LoadAsync(
        Guid orgId, DateTimeOffset since, CancellationToken ct = default)
    {
        var tasks = await db.ProductionTasks.IgnoreQueryFilters().AsNoTracking()
            .Where(t => t.OrgId == orgId)
            .OrderByDescending(t => t.CreatedAtUtc).Take(TaskCap).ToListAsync(ct);
        var operations = await db.ProductionOperations.IgnoreQueryFilters().AsNoTracking()
            .Where(o => o.OrgId == orgId
                && (o.CreatedAtUtc >= since
                    || (o.CompletedAtUtc != null && o.CompletedAtUtc >= since)
                    || o.Status == ProductionOperationStatus.InProgress
                    || o.Status == ProductionOperationStatus.Pending))
            .OrderByDescending(o => o.CreatedAtUtc).Take(OperationCap).ToListAsync(ct);
        var cases = await db.Cases.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.OrgId == orgId
                && (c.CreatedAtUtc >= since
                    || (c.SubmittedAtUtc != null && c.SubmittedAtUtc >= since)
                    || (c.DecidedAtUtc != null && c.DecidedAtUtc >= since)
                    || c.Status == CaseStatus.Draft || c.Status == CaseStatus.Submitted
                    || c.Status == CaseStatus.Accepted))
            .OrderByDescending(c => c.CreatedAtUtc).Take(CaseCap).ToListAsync(ct);
        var workcells = await db.Workcells.IgnoreQueryFilters().AsNoTracking()
            .Where(w => w.OrgId == orgId)
            .ToListAsync(ct);
        var links = await db.WorkcellEquipmentLinks.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.OrgId == orgId).ToListAsync(ct);
        var equipment = await db.Equipment.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.OrgId == orgId).ToListAsync(ct);
        var holds = await db.QualityHolds.IgnoreQueryFilters().AsNoTracking()
            .Where(h => h.OrgId == orgId && h.Status == QualityHoldStatus.Active)
            .ToListAsync(ct);
        var inspections = await db.QualityInspections.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.OrgId == orgId && i.CreatedAtUtc >= since)
            .OrderByDescending(i => i.CreatedAtUtc).Take(InspectionCap).ToListAsync(ct);
        var dependencies = await db.TaskDependencies.IgnoreQueryFilters().AsNoTracking()
            .Where(d => d.OrgId == orgId).Take(TaskCap).ToListAsync(ct);
        return new ForecastRawData(TaskCap, tasks, operations, cases, workcells, links,
            equipment, holds, inspections, dependencies);
    }
}
