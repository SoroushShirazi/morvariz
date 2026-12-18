// Batch87: quality stores (thin EF wrappers; rules live in the services).

using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Quality;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Quality.Stores;

public sealed class QualityTemplateStore(OperationsDbContext db) : IQualityTemplateStore
{
    public Task<QualityTemplate?> GetAsync(Guid templateId, CancellationToken ct = default) =>
        db.QualityTemplates.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.TemplateId == templateId, ct);

    public Task<QualityTemplate?> GetByTitleAsync(Guid orgId, string title, CancellationToken ct = default) =>
        db.QualityTemplates.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(t => t.OrgId == orgId && t.Title == title, ct);

    public Task<List<QualityTemplate>> SearchAsync(Guid orgId, string? query, string? category, int cap, CancellationToken ct = default)
    {
        var q = db.QualityTemplates.IgnoreQueryFilters().AsNoTracking().Where(t => t.OrgId == orgId);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var needle = query.Trim();
            q = q.Where(t => t.Title.Contains(needle));
        }
        if (!string.IsNullOrWhiteSpace(category)) q = q.Where(t => t.Category == category);
        return q.OrderBy(t => t.Title).ThenBy(t => t.CreatedAtUtc).Take(cap).ToListAsync(ct);
    }

    public Task AddAsync(QualityTemplate template, CancellationToken ct = default)
    {
        db.QualityTemplates.Add(template);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(QualityTemplate template, CancellationToken ct = default)
    {
        if (db.Entry(template).State == EntityState.Detached) db.QualityTemplates.Update(template);
        return Task.CompletedTask;
    }
}

public sealed class QualityTemplateRevisionStore(OperationsDbContext db) : IQualityTemplateRevisionStore
{
    public Task<QualityTemplateRevision?> GetAsync(Guid revisionId, CancellationToken ct = default) =>
        db.QualityTemplateRevisions.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.RevisionId == revisionId, ct);

    public Task<List<QualityTemplateRevision>> ListForTemplateAsync(Guid orgId, Guid templateId, CancellationToken ct = default) =>
        db.QualityTemplateRevisions.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId && r.TemplateId == templateId)
            .OrderBy(r => r.RevisionNumber).ToListAsync(ct);

    public Task AddAsync(QualityTemplateRevision revision, CancellationToken ct = default)
    {
        db.QualityTemplateRevisions.Add(revision);
        return Task.CompletedTask;
    }
}

public sealed class NonconformanceStore(OperationsDbContext db) : INonconformanceStore
{
    public Task<Nonconformance?> GetAsync(Guid ncrId, CancellationToken ct = default) =>
        db.Nonconformances.IgnoreQueryFilters().FirstOrDefaultAsync(n => n.NcrId == ncrId, ct);

    public Task<Nonconformance?> GetByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default) =>
        db.Nonconformances.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(n => n.OrgId == orgId && n.OpKey == opKey, ct);

    public Task<List<Nonconformance>> ListForCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        db.Nonconformances.IgnoreQueryFilters().AsNoTracking()
            .Where(n => n.OrgId == orgId && n.CaseId == caseId)
            .OrderByDescending(n => n.CreatedAtUtc).ToListAsync(ct);

    public Task<List<Nonconformance>> ListOpenAsync(Guid orgId, int cap, CancellationToken ct = default) =>
        db.Nonconformances.IgnoreQueryFilters().AsNoTracking()
            .Where(n => n.OrgId == orgId && n.Status != NonconformanceStatus.Closed)
            .OrderBy(n => n.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task<List<Nonconformance>> ListForInspectionAsync(Guid orgId, Guid inspectionId, CancellationToken ct = default) =>
        db.Nonconformances.IgnoreQueryFilters().AsNoTracking()
            .Where(n => n.OrgId == orgId && n.InspectionId == inspectionId)
            .OrderBy(n => n.CreatedAtUtc).ToListAsync(ct);

    public Task AddAsync(Nonconformance ncr, CancellationToken ct = default)
    {
        db.Nonconformances.Add(ncr);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Nonconformance ncr, CancellationToken ct = default)
    {
        var tracked = db.Nonconformances.Local.FirstOrDefault(x => x.NcrId == ncr.NcrId);
        if (tracked is not null && !ReferenceEquals(tracked, ncr))
            db.Entry(tracked).CurrentValues.SetValues(ncr);
        else if (db.Entry(ncr).State == EntityState.Detached)
            db.Nonconformances.Update(ncr);
        return Task.CompletedTask;
    }
}

public sealed class QualityInvestigationStore(OperationsDbContext db) : IQualityInvestigationStore
{
    public Task<QualityInvestigation?> GetAsync(Guid investigationId, CancellationToken ct = default) =>
        db.QualityInvestigations.IgnoreQueryFilters().FirstOrDefaultAsync(i => i.InvestigationId == investigationId, ct);

    public Task<QualityInvestigation?> GetByNcrAsync(Guid orgId, Guid ncrId, CancellationToken ct = default) =>
        db.QualityInvestigations.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(i => i.OrgId == orgId && i.NcrId == ncrId, ct);

    public Task AddAsync(QualityInvestigation investigation, CancellationToken ct = default)
    {
        db.QualityInvestigations.Add(investigation);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(QualityInvestigation investigation, CancellationToken ct = default)
    {
        var tracked = db.QualityInvestigations.Local.FirstOrDefault(x => x.InvestigationId == investigation.InvestigationId);
        if (tracked is not null && !ReferenceEquals(tracked, investigation))
            db.Entry(tracked).CurrentValues.SetValues(investigation);
        else if (db.Entry(investigation).State == EntityState.Detached)
            db.QualityInvestigations.Update(investigation);
        return Task.CompletedTask;
    }
}

public sealed class CorrectiveActionStore(OperationsDbContext db) : ICorrectiveActionStore
{
    public Task<CorrectiveAction?> GetAsync(Guid actionId, CancellationToken ct = default) =>
        db.CorrectiveActions.IgnoreQueryFilters().FirstOrDefaultAsync(a => a.ActionId == actionId, ct);

    public Task<List<CorrectiveAction>> ListForInvestigationAsync(Guid orgId, Guid investigationId, CancellationToken ct = default) =>
        db.CorrectiveActions.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.OrgId == orgId && a.InvestigationId == investigationId)
            .OrderBy(a => a.CreatedAtUtc).ToListAsync(ct);

    public Task<List<CorrectiveAction>> ListOpenAsync(Guid orgId, int cap, CancellationToken ct = default) =>
        db.CorrectiveActions.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.OrgId == orgId && a.Status != CorrectiveActionStatus.Closed)
            .OrderBy(a => a.DueDate == null).ThenBy(a => a.DueDate).ThenBy(a => a.CreatedAtUtc)
            .Take(cap).ToListAsync(ct);

    public Task AddAsync(CorrectiveAction action, CancellationToken ct = default)
    {
        db.CorrectiveActions.Add(action);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(CorrectiveAction action, CancellationToken ct = default)
    {
        var tracked = db.CorrectiveActions.Local.FirstOrDefault(x => x.ActionId == action.ActionId);
        if (tracked is not null && !ReferenceEquals(tracked, action))
            db.Entry(tracked).CurrentValues.SetValues(action);
        else if (db.Entry(action).State == EntityState.Detached)
            db.CorrectiveActions.Update(action);
        return Task.CompletedTask;
    }
}

public sealed class CapaEffectivenessReviewStore(OperationsDbContext db) : ICapaEffectivenessReviewStore
{
    public Task<CapaEffectivenessReview?> GetAsync(Guid reviewId, CancellationToken ct = default) =>
        db.CapaEffectivenessReviews.IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.ReviewId == reviewId, ct);

    public Task<List<CapaEffectivenessReview>> ListForActionAsync(Guid orgId, Guid actionId,
        CancellationToken ct = default) =>
        db.CapaEffectivenessReviews.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId && r.ActionId == actionId)
            .OrderBy(r => r.ReviewedAtUtc).ToListAsync(ct);

    public Task AddAsync(CapaEffectivenessReview review, CancellationToken ct = default)
    {
        db.CapaEffectivenessReviews.Add(review);
        return Task.CompletedTask;
    }
}

public sealed class QualityReleaseStore(OperationsDbContext db) : IQualityReleaseStore
{
    public Task<QualityRelease?> GetAsync(Guid releaseId, CancellationToken ct = default) =>
        db.QualityReleases.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.ReleaseId == releaseId, ct);

    public Task<List<QualityRelease>> ListForCaseAsync(Guid orgId, Guid caseId,
        CancellationToken ct = default) =>
        db.QualityReleases.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId && r.CaseId == caseId)
            .OrderByDescending(r => r.RequestedAtUtc).ToListAsync(ct);

    public Task<QualityRelease?> FindPendingAsync(Guid orgId, Guid caseId,
        CancellationToken ct = default) =>
        db.QualityReleases.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId && r.CaseId == caseId
                && r.Status == QualityReleaseStatus.Pending)
            .OrderByDescending(r => r.RequestedAtUtc).FirstOrDefaultAsync(ct);

    public Task<QualityRelease?> FindApprovedAsync(Guid orgId, Guid caseId,
        CancellationToken ct = default) =>
        db.QualityReleases.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId && r.CaseId == caseId
                && r.Status == QualityReleaseStatus.Approved)
            .OrderByDescending(r => r.DecidedAtUtc).FirstOrDefaultAsync(ct);

    public async Task<(List<QualityRelease> Items, int Total)> SearchAsync(
        Guid orgId, string? status, Guid? caseId, int page, int pageSize, CancellationToken ct = default)
    {
        var q = db.QualityReleases.IgnoreQueryFilters().AsNoTracking().Where(r => r.OrgId == orgId);
        if (caseId.HasValue) q = q.Where(r => r.CaseId == caseId);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<QualityReleaseStatus>(status, true, out var parsed))
            q = q.Where(r => r.Status == parsed);
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(r => r.RequestedAtUtc).ThenBy(r => r.ReleaseId)
            .Skip((Math.Max(1, page) - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (items, total);
    }

    public Task AddAsync(QualityRelease release, CancellationToken ct = default)
    {
        db.QualityReleases.Add(release);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(QualityRelease release, CancellationToken ct = default)
    {
        var tracked = db.QualityReleases.Local.FirstOrDefault(x => x.ReleaseId == release.ReleaseId);
        if (tracked is not null && !ReferenceEquals(tracked, release))
            db.Entry(tracked).CurrentValues.SetValues(release);
        else if (db.Entry(release).State == EntityState.Detached)
            db.QualityReleases.Update(release);
        return Task.CompletedTask;
    }
}

public sealed class QualityHoldStore(OperationsDbContext db) : IQualityHoldStore
{
    public Task<QualityHold?> GetAsync(Guid holdId, CancellationToken ct = default) =>
        db.QualityHolds.IgnoreQueryFilters().FirstOrDefaultAsync(h => h.HoldId == holdId, ct);

    public Task<List<QualityHold>> ListActiveForScopeAsync(Guid orgId, HoldScopeKind kind, Guid scopeId, CancellationToken ct = default) =>
        db.QualityHolds.IgnoreQueryFilters().AsNoTracking()
            .Where(h => h.OrgId == orgId && h.ScopeKind == kind && h.ScopeId == scopeId
                && h.Status == QualityHoldStatus.Active)
            .OrderByDescending(h => h.CreatedAtUtc).ToListAsync(ct);

    public Task<List<QualityHold>> ListRecentAsync(Guid orgId, int cap, CancellationToken ct = default) =>
        db.QualityHolds.IgnoreQueryFilters().AsNoTracking()
            .Where(h => h.OrgId == orgId)
            .OrderByDescending(h => h.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task AddAsync(QualityHold hold, CancellationToken ct = default)
    {
        db.QualityHolds.Add(hold);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(QualityHold hold, CancellationToken ct = default)
    {
        var tracked = db.QualityHolds.Local.FirstOrDefault(x => x.HoldId == hold.HoldId);
        if (tracked is not null && !ReferenceEquals(tracked, hold))
            db.Entry(tracked).CurrentValues.SetValues(hold);
        else if (db.Entry(hold).State == EntityState.Detached)
            db.QualityHolds.Update(hold);
        return Task.CompletedTask;
    }
}
