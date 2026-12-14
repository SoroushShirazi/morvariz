// Feature 37: bounded cross-tenant read for the delay monitor. The only
// cross-tenant read in the tracking slice; tenant filtering resumes for every
// subsequent source lookup and notification write.

using DentalLab.Application.Portal.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Cases.Stores;

public sealed class CaseTrackingMonitorStore(OperationsDbContext db) : ICaseTrackingMonitorStore
{
    public async Task<List<CaseTrackingMonitorCase>> ListActiveWithDueDateAsync(
        int take, CancellationToken ct = default)
    {
        take = Math.Clamp(take <= 0 ? 200 : take, 1, 500);
        return await db.Cases.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.DueDate != null
                && (c.Status == CaseStatus.Submitted || c.Status == CaseStatus.Accepted
                    || c.Status == CaseStatus.Completed))
            .OrderBy(c => c.DueDate)
            .ThenBy(c => c.CaseId)
            .Take(take)
            .Select(c => new CaseTrackingMonitorCase(c.OrgId, c.CaseId, c.ClinicId))
            .ToListAsync(ct);
    }
}
