// MP26: append/update-only insight review persistence. Evidence is a bounded
// JSON snapshot of source ids; original quality records are never modified.

using DentalLab.Application.QualityIntelligence.Ports;
using DentalLab.Domain.Quality;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.QualityIntelligence;

public sealed class EfQualityInsightStore(OperationsDbContext db) : IQualityInsightStore
{
    public Task<QualityInsight?> GetByKeyAsync(
        Guid orgId, string insightKey, CancellationToken ct = default) =>
        db.QualityInsights.IgnoreQueryFilters()
            .FirstOrDefaultAsync(i => i.OrgId == orgId && i.InsightKey == insightKey, ct);

    public async Task<IReadOnlyList<QualityInsight>> ListAsync(
        Guid orgId, int take, CancellationToken ct = default) =>
        await db.QualityInsights.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.OrgId == orgId)
            .OrderByDescending(i => i.UpdatedAtUtc).Take(take).ToListAsync(ct);

    public Task AddAsync(QualityInsight insight, CancellationToken ct = default)
    {
        db.QualityInsights.Add(insight);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(QualityInsight insight, CancellationToken ct = default)
    {
        if (db.Entry(insight).State == EntityState.Detached)
            db.QualityInsights.Update(insight);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
