// G44: import store implementation (thin EF wrapper; guards live in ImportService).

using DentalLab.Application.Import.Ports;
using DentalLab.Domain.Import;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Import.Stores;

public sealed class ImportJobStore(OperationsDbContext db) : IImportJobStore
{
    public async Task<ImportJob?> GetAsync(Guid jobId, CancellationToken ct = default) =>
        await db.ImportJobs.IgnoreQueryFilters().SingleOrDefaultAsync(j => j.JobId == jobId, ct);

    public async Task<ImportJobPage> ListAsync(Guid orgId, int page, int pageSize, CancellationToken ct = default)
    {
        var q = db.ImportJobs.IgnoreQueryFilters().AsNoTracking().Where(j => j.OrgId == orgId);
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(j => j.CreatedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new ImportJobPage(items, total);
    }

    public async Task AddAsync(ImportJob job, CancellationToken ct = default) =>
        await db.ImportJobs.AddAsync(job, ct);

    public Task UpdateAsync(ImportJob job, CancellationToken ct = default)
    {
        db.ImportJobs.Update(job);
        return Task.CompletedTask;
    }
}
