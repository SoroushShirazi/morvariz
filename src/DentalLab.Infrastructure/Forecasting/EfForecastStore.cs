// MP25: immutable forecast persistence. Predictions are append-only snapshots;
// scenarios and feedback are separate tenant-scoped records.

using DentalLab.Application.Forecasting.Ports;
using DentalLab.Domain.Forecasting;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Forecasting;

public sealed class EfForecastStore(OperationsDbContext db) : IForecastStore
{
    public Task<ForecastRun?> GetRunAsync(Guid orgId, Guid runId, CancellationToken ct = default) =>
        db.ForecastRuns.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(r => r.OrgId == orgId && r.RunId == runId, ct);

    public Task<ForecastRun?> FindByDedupeAsync(Guid orgId, string dedupeKey, CancellationToken ct = default) =>
        db.ForecastRuns.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(r => r.OrgId == orgId && r.DedupeKey == dedupeKey, ct);

    public async Task<IReadOnlyList<ForecastRun>> ListRunsAsync(
        Guid orgId, string? targetKey, string? scopeKind, Guid? scopeId, int take,
        CancellationToken ct = default)
    {
        var q = db.ForecastRuns.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId);
        if (!string.IsNullOrWhiteSpace(targetKey)) q = q.Where(r => r.TargetKey == targetKey);
        if (!string.IsNullOrWhiteSpace(scopeKind)) q = q.Where(r => r.ScopeKind == scopeKind);
        if (scopeId.HasValue) q = q.Where(r => r.ScopeId == scopeId);
        return await q.OrderByDescending(r => r.GeneratedAtUtc).Take(take).ToListAsync(ct);
    }

    public Task AddRunAsync(ForecastRun run, CancellationToken ct = default)
    {
        db.ForecastRuns.Add(run);
        return Task.CompletedTask;
    }

    public async Task AddPointsAsync(IReadOnlyList<ForecastPoint> points, CancellationToken ct = default)
    {
        if (points.Count > 0) await db.ForecastPoints.AddRangeAsync(points, ct);
    }

    public async Task<IReadOnlyList<ForecastPoint>> ListPointsAsync(
        Guid orgId, Guid runId, CancellationToken ct = default) =>
        await db.ForecastPoints.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.OrgId == orgId && p.RunId == runId)
            .OrderBy(p => p.Ordinal).ToListAsync(ct);

    public Task<ForecastScenario?> GetScenarioAsync(
        Guid orgId, Guid scenarioId, CancellationToken ct = default) =>
        db.ForecastScenarios.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(s => s.OrgId == orgId && s.ScenarioId == scenarioId, ct);

    public async Task<IReadOnlyList<ForecastScenario>> ListScenariosAsync(
        Guid orgId, int take, CancellationToken ct = default) =>
        await db.ForecastScenarios.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.OrgId == orgId)
            .OrderByDescending(s => s.CreatedAtUtc).Take(take).ToListAsync(ct);

    public Task AddScenarioAsync(ForecastScenario scenario, CancellationToken ct = default)
    {
        db.ForecastScenarios.Add(scenario);
        return Task.CompletedTask;
    }

    public Task AddFeedbackAsync(ForecastFeedback feedback, CancellationToken ct = default)
    {
        db.ForecastFeedback.Add(feedback);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<ForecastFeedback>> ListFeedbackAsync(
        Guid orgId, int take, CancellationToken ct = default) =>
        await db.ForecastFeedback.IgnoreQueryFilters().AsNoTracking()
            .Where(f => f.OrgId == orgId)
            .OrderByDescending(f => f.CreatedAtUtc).Take(take).ToListAsync(ct);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
